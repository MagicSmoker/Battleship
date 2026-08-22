using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;
using Raylib_cs;

namespace Battleship;

public enum GameState
{
    ModeSelect,
    NetConfig,
    NetConnecting,
    HostWaiting,
    JoinEnterCode,
    JoinConnecting,
    JoinWaiting,
    NetError,
    Settings,
    PassDevice,
    Placement,
    PlacementWaiting,
    Battle,
    ShotResult,
    StartBattle,
    GameOver,
}

public enum Role { Local, Host, Client }

public class GameSettings
{
    public string RulesetKey = Rulesets.DefaultKey;
    public bool Salvo = Rulesets.DefaultSalvo;
    public bool RevealShipType = Rulesets.DefaultRevealShipType;
}

public class Game
{
    private const float ResultPause = 5.0f;

    private static readonly HashSet<GameState> NetworkMenuStates = new()
    {
        GameState.NetConfig, GameState.NetConnecting, GameState.HostWaiting,
        GameState.JoinEnterCode, GameState.JoinConnecting, GameState.JoinWaiting, GameState.NetError,
    };

    private static readonly string[] SettingsOptions = { "ruleset", "salvo", "reveal_ship_type" };

    public GameState State;
    public bool ShouldQuit;

    // ---- networking ----
    public Role RoleValue = Role.Local;
    private RelayConnection? _net;
    public int ModeSelection;
    private Role? _pendingRole;
    private TextInputWidget? _textInput;
    public string? RoomCode;
    public string NetStatusMessage = "";
    public string NetErrorMessage = "";
    private readonly object _pendingConnectLock = new();
    private (RelayConnection? conn, string? err)? _pendingConnectResult;

    // ---- lobby chat ----
    public List<string> ChatLog = new();
    public string ChatInput = "";
    // Each player picks their own voice; it's sent along with their chat
    // messages so the opponent's client knows which voice to speak them in.
    public bool MyVoiceMale;

    // ---- settings ----
    public readonly GameSettings Settings = new();
    public int SettingsSelection;

    // ---- players ----
    public Board?[] Boards = new Board?[2];
    public TargetGrid?[] TargetGrids = new TargetGrid?[2];
    public int ActivePlayer;   // whose turn / whose screen, and whose placement in progress
    public int Attacker;       // whose turn it is to shoot, during Battle
    public int Winner = -1;

    // placement state
    public int[] PlaceCursor = { 0, 0 };
    public bool PlaceHorizontal = true;
    private bool _opponentPlaced;

    // battle state
    public int[] TargetCursor = { 0, 0 };
    public List<(int, int)> PendingShots = new();
    public int ShotsAllowed = 1;
    public string ResultMessage = "";
    private float _resultTimer;
    private bool _pendingGameOver;
    public readonly List<Explosion> Explosions = new();

    // pass-device (hotseat)
    private GameState _passDeviceNextState;
    public string PassDeviceMessage = "";

    private readonly SoundBank _sounds = new();
    private static readonly Random Rng = new();

    public Game()
    {
        State = GameState.ModeSelect;
    }

    // ------------------------------------------------------------------ setup
    private Board NewBoard()
    {
        var ruleset = Rulesets.ByKey(Settings.RulesetKey);
        return new Board(ruleset.Rows, ruleset.Cols, ruleset.Ships);
    }

    private TargetGrid NewTargetGrid()
    {
        var ruleset = Rulesets.ByKey(Settings.RulesetKey);
        return new TargetGrid(ruleset.Rows, ruleset.Cols);
    }

    private void BeginPlacement()
    {
        Boards[0] = NewBoard();
        Boards[1] = NewBoard();
        TargetGrids[0] = NewTargetGrid();
        TargetGrids[1] = NewTargetGrid();
        _opponentPlaced = false;
        PlaceCursor = new[] { 0, 0 };
        PlaceHorizontal = true;
        if (RoleValue == Role.Local)
        {
            ActivePlayer = 0;
            GoPassDevice("Pass to Player 1", GameState.Placement);
        }
        else
        {
            ActivePlayer = 0;
            State = GameState.Placement;
        }
    }

    private void GoPassDevice(string message, GameState nextState)
    {
        PassDeviceMessage = message;
        _passDeviceNextState = nextState;
        State = GameState.PassDevice;
    }

    private Board CurrentBoard() => Boards[ActivePlayer]!;

    // -------------------------------------------------------------- networking
    private void OnRelayConnected(RelayConnection? conn, string? err)
    {
        lock (_pendingConnectLock) { _pendingConnectResult = (conn, err); }
    }

    private void CancelNetwork()
    {
        _net?.Close();
        _net = null;
        RoleValue = Role.Local;
        RoomCode = null;
        _pendingRole = null;
        ChatLog = new();
        ChatInput = "";
        State = GameState.ModeSelect;
    }

    public void Shutdown()
    {
        _net?.Close();
        _net = null;
    }

    private void PollNetwork()
    {
        foreach (var msg in _net!.Poll())
        {
            switch (msg["type"]?.GetValue<string>())
            {
                case "_disconnected":
                    NetErrorMessage = "Lost connection to the relay server.";
                    State = GameState.NetError;
                    break;
                case "room_created":
                    RoomCode = msg["code"]!.GetValue<string>();
                    NetStatusMessage = "Waiting for opponent...";
                    break;
                case "peer_connected":
                    if (RoleValue == Role.Host)
                    {
                        SettingsSelection = 0;
                        State = GameState.Settings;
                    }
                    break;
                case "joined":
                    if (RoleValue == Role.Client)
                    {
                        State = GameState.JoinWaiting;
                        NetStatusMessage = "Connected! Waiting for host to choose settings...";
                    }
                    break;
                case "error":
                    NetErrorMessage = msg["message"]?.GetValue<string>() ?? "Unknown error.";
                    State = GameState.NetError;
                    break;
                case "peer_disconnected":
                    NetErrorMessage = "Opponent disconnected.";
                    State = GameState.NetError;
                    break;
                case "relay":
                    if (msg["payload"] is JsonObject payloadObj) HandleGameMessage(payloadObj);
                    break;
            }
        }
    }

    private void HandleGameMessage(JsonObject payload)
    {
        string? msgType = payload["type"]?.GetValue<string>();
        switch (msgType)
        {
            case "settings":
                Settings.RulesetKey = payload["ruleset"]!.GetValue<string>();
                Settings.Salvo = payload["salvo"]!.GetValue<bool>();
                Settings.RevealShipType = payload["reveal_ship_type"]!.GetValue<bool>();
                Attacker = 0; // host always fires first
                BeginPlacement();
                break;
            case "placement_ready":
                _opponentPlaced = true;
                if (Boards[0]!.FullyPlaced && (State == GameState.PlacementWaiting || State == GameState.Placement))
                    StartBattle();
                break;
            case "shot":
            {
                var cells = new List<(int, int)>();
                foreach (var cn in payload["cells"]!.AsArray())
                {
                    var ca = cn!.AsArray();
                    cells.Add((ca[0]!.GetValue<int>(), ca[1]!.GetValue<int>()));
                }
                ResolveIncomingShot(cells);
                break;
            }
            case "shot_result":
            {
                var results = new List<JsonObject>();
                foreach (var rn in payload["results"]!.AsArray()) results.Add(rn!.AsObject());
                bool gameOver = payload["game_over"]?.GetValue<bool>() ?? false;
                ApplyShotResult(results, gameOver);
                break;
            }
            case "chat":
            {
                string text = payload["text"]?.GetValue<string>() ?? "";
                bool senderMale = payload["male"]?.GetValue<bool>() ?? false;
                AddChatLine("Them", text);
                _sounds.SpeakText(text, senderMale);
                break;
            }
        }
    }

    private void AddChatLine(string sender, string text)
    {
        if (text.Length == 0) return;
        ChatLog.Add($"{sender}: {text}");
        if (ChatLog.Count > 20) ChatLog.RemoveAt(0);
    }

    private void HandleChatTyping()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.F2))
        {
            MyVoiceMale = !MyVoiceMale;
            _sounds.PlayMenu();
            return;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Enter))
        {
            string text = ChatInput.Trim();
            if (text.Length > 0)
            {
                AddChatLine("You", text);
                _net?.SendGameMessage(new JsonObject { ["type"] = "chat", ["text"] = text, ["male"] = MyVoiceMale });
            }
            ChatInput = "";
            return;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && ChatInput.Length > 0)
            ChatInput = ChatInput[..^1];

        int c;
        while ((c = Raylib.GetCharPressed()) != 0)
        {
            char ch = (char)c;
            if (!char.IsControl(ch) && ChatInput.Length < 140) ChatInput += ch;
        }
    }

    private void ConfirmModeSelect()
    {
        if (ModeSelection == 0)
        {
            RoleValue = Role.Local;
            SettingsSelection = 0;
            State = GameState.Settings;
        }
        else
        {
            _pendingRole = ModeSelection == 1 ? Role.Host : Role.Client;
            RoleValue = _pendingRole.Value;
            _textInput = new TextInputWidget("Relay Server Address (host:port)", NetConfig.LoadRelayAddress());
            State = GameState.NetConfig;
        }
    }

    // ----------------------------------------------------------------- input
    public void HandleInput()
    {
        switch (State)
        {
            case GameState.ModeSelect:
                HandleModeSelect();
                break;
            case GameState.NetConfig:
                HandleNetConfig();
                break;
            case GameState.NetConnecting:
            case GameState.HostWaiting:
            case GameState.JoinConnecting:
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) CancelNetwork();
                break;
            case GameState.JoinWaiting:
                HandleChatTyping();
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) CancelNetwork();
                break;
            case GameState.JoinEnterCode:
                HandleJoinCode();
                break;
            case GameState.NetError:
                if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Escape))
                    CancelNetwork();
                break;
            case GameState.Settings:
                HandleSettings();
                break;
            case GameState.PassDevice:
                if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Space))
                {
                    _sounds.PlayMenu();
                    State = _passDeviceNextState;
                }
                break;
            case GameState.Placement:
                HandlePlacement();
                break;
            case GameState.PlacementWaiting:
                if (Raylib.IsKeyPressed(KeyboardKey.Escape) && RoleValue != Role.Local) CancelNetwork();
                break;
            case GameState.Battle:
                HandleBattle();
                break;
            case GameState.ShotResult:
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) QuitToMenu();
                break;
            case GameState.GameOver:
                HandleGameOver();
                break;
        }
    }

    private void HandleModeSelect()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.W))
            ModeSelection = (ModeSelection - 1 + UI.ModeOptions.Length) % UI.ModeOptions.Length;
        else if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.S))
            ModeSelection = (ModeSelection + 1) % UI.ModeOptions.Length;
        else if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            _sounds.PlayMenu();
            ConfirmModeSelect();
        }
        else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            ShouldQuit = true;
    }

    private void HandleNetConfig()
    {
        _textInput!.Update();
        if (_textInput.Done)
        {
            string address = _textInput.Value.Trim();
            NetConfig.SaveRelayAddress(address);
            NetStatusMessage = "Connecting to relay...";
            State = GameState.NetConnecting;
            RelayConnection.ConnectAsync(address, OnRelayConnected);
        }
        else if (_textInput.Cancelled)
        {
            State = GameState.ModeSelect;
        }
    }

    private void HandleJoinCode()
    {
        _textInput!.Update();
        if (_textInput.Done)
        {
            string code = _textInput.Value.Trim().ToUpperInvariant();
            _net!.Send(new JsonObject { ["type"] = "join", ["code"] = code });
            NetStatusMessage = "Joining room...";
            State = GameState.JoinConnecting;
        }
        else if (_textInput.Cancelled)
        {
            CancelNetwork();
        }
    }

    private void HandleSettings()
    {
        if (RoleValue != Role.Local) HandleChatTyping();
        if (RoleValue == Role.Client) return; // joiner doesn't choose settings
        if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.W))
            SettingsSelection = (SettingsSelection - 1 + SettingsOptions.Length) % SettingsOptions.Length;
        else if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.S))
            SettingsSelection = (SettingsSelection + 1) % SettingsOptions.Length;
        else if (Raylib.IsKeyPressed(KeyboardKey.Left) || Raylib.IsKeyPressed(KeyboardKey.A))
            AdjustSetting(-1);
        else if (Raylib.IsKeyPressed(KeyboardKey.Right) || Raylib.IsKeyPressed(KeyboardKey.D))
            AdjustSetting(1);
        else if ((RoleValue == Role.Local && (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Space)))
                 || Raylib.IsKeyPressed(KeyboardKey.F1))
        {
            _sounds.PlayMenu();
            Attacker = 0;
            if (_net != null)
            {
                _net.SendGameMessage(new JsonObject
                {
                    ["type"] = "settings",
                    ["ruleset"] = Settings.RulesetKey,
                    ["salvo"] = Settings.Salvo,
                    ["reveal_ship_type"] = Settings.RevealShipType,
                });
            }
            BeginPlacement();
        }
        else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            if (RoleValue == Role.Local) State = GameState.ModeSelect;
            else CancelNetwork();
        }
    }

    private void AdjustSetting(int direction)
    {
        switch (SettingsOptions[SettingsSelection])
        {
            case "ruleset":
                int idx = Array.FindIndex(Rulesets.Order, r => r.Key == Settings.RulesetKey);
                idx = (idx + direction + Rulesets.Order.Length) % Rulesets.Order.Length;
                Settings.RulesetKey = Rulesets.Order[idx].Key;
                break;
            case "salvo":
                Settings.Salvo = !Settings.Salvo;
                break;
            case "reveal_ship_type":
                Settings.RevealShipType = !Settings.RevealShipType;
                break;
        }
    }

    private void HandlePlacement()
    {
        var board = CurrentBoard();
        int rows = board.Rows, cols = board.Cols;
        if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.W))
            PlaceCursor[0] = (PlaceCursor[0] - 1 + rows) % rows;
        else if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.S))
            PlaceCursor[0] = (PlaceCursor[0] + 1) % rows;
        else if (Raylib.IsKeyPressed(KeyboardKey.Left) || Raylib.IsKeyPressed(KeyboardKey.A))
            PlaceCursor[1] = (PlaceCursor[1] - 1 + cols) % cols;
        else if (Raylib.IsKeyPressed(KeyboardKey.Right) || Raylib.IsKeyPressed(KeyboardKey.D))
            PlaceCursor[1] = (PlaceCursor[1] + 1) % cols;
        else if (Raylib.IsKeyPressed(KeyboardKey.R))
            PlaceHorizontal = !PlaceHorizontal;
        else if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
            board.RemoveLastShip();
        else if (Raylib.IsKeyPressed(KeyboardKey.Tab))
            AutoPlaceRemaining(board);
        else if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Space))
            TryPlaceCurrentShip(board);
        else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            QuitToMenu();
    }

    /// Ends the current game and returns to the main menu - disconnecting from
    /// the opponent for network games, or just backing out for local hotseat.
    private void QuitToMenu()
    {
        if (RoleValue == Role.Local) State = GameState.ModeSelect;
        else CancelNetwork();
    }

    private void TryPlaceCurrentShip(Board board)
    {
        var next = board.NextShipToPlace();
        if (next is null)
        {
            FinishPlacement();
            return;
        }
        var (name, length) = next.Value;
        int row = PlaceCursor[0], col = PlaceCursor[1];
        if (board.PlaceShip(name, row, col, length, PlaceHorizontal))
        {
            _sounds.PlayPlace();
            if (board.FullyPlaced) FinishPlacement();
        }
        else
        {
            _sounds.PlayInvalid();
        }
    }

    private void AutoPlaceRemaining(Board board)
    {
        while (!board.FullyPlaced)
        {
            var (name, length) = board.NextShipToPlace()!.Value;
            for (int attempt = 0; attempt < 500; attempt++)
            {
                bool horizontal = Rng.Next(2) == 0;
                int row = Rng.Next(board.Rows);
                int col = Rng.Next(board.Cols);
                if (board.PlaceShip(name, row, col, length, horizontal)) break;
            }
        }
        _sounds.PlayPlace();
        FinishPlacement();
    }

    private void FinishPlacement()
    {
        if (RoleValue == Role.Local)
        {
            if (ActivePlayer == 0)
            {
                ActivePlayer = 1;
                PlaceCursor = new[] { 0, 0 };
                PlaceHorizontal = true;
                GoPassDevice("Pass to Player 2", GameState.Placement);
            }
            else
            {
                Attacker = 0;
                GoPassDevice("Player 1 fires first!", GameState.StartBattle);
            }
        }
        else
        {
            _net?.SendGameMessage(new JsonObject { ["type"] = "placement_ready" });
            if (_opponentPlaced)
            {
                StartBattle();
            }
            else
            {
                NetStatusMessage = "Waiting for opponent to finish placing...";
                State = GameState.PlacementWaiting;
            }
        }
    }

    private void StartBattle()
    {
        ActivePlayer = 0;
        TargetCursor = new[] { 0, 0 };
        PendingShots = new List<(int, int)>();
        UpdateShotsAllowed();
        State = GameState.Battle;
    }

    private void UpdateShotsAllowed()
    {
        var board = RoleValue == Role.Local ? Boards[Attacker]! : Boards[0]!;
        ShotsAllowed = Settings.Salvo ? Math.Max(1, board.ShipsAfloat) : 1;
    }

    public bool IsMyTurn()
    {
        if (RoleValue == Role.Local) return true;
        if (RoleValue == Role.Client) return Attacker == 1;
        return Attacker == 0;
    }

    /// The lobby: paired with an opponent, settings not yet confirmed - the only
    /// screens where a chat box makes sense (both players present, game not
    /// underway yet, so there's ample keyboard bandwidth for free typing).
    public bool IsChatEligible() =>
        RoleValue != Role.Local && _net != null && (State == GameState.Settings || State == GameState.JoinWaiting);

    private void HandleBattle()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            QuitToMenu();
            return;
        }
        if (!IsMyTurn()) return; // waiting on opponent (network) - nothing to do
        var targetGrid = RoleValue == Role.Local ? TargetGrids[ActivePlayer]! : TargetGrids[0]!;
        int rows = Boards[ActivePlayer]!.Rows;
        int cols = Boards[ActivePlayer]!.Cols;

        if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.W))
            TargetCursor[0] = (TargetCursor[0] - 1 + rows) % rows;
        else if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.S))
            TargetCursor[0] = (TargetCursor[0] + 1) % rows;
        else if (Raylib.IsKeyPressed(KeyboardKey.Left) || Raylib.IsKeyPressed(KeyboardKey.A))
            TargetCursor[1] = (TargetCursor[1] - 1 + cols) % cols;
        else if (Raylib.IsKeyPressed(KeyboardKey.Right) || Raylib.IsKeyPressed(KeyboardKey.D))
            TargetCursor[1] = (TargetCursor[1] + 1) % cols;
        else if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.Space))
            QueueOrFireShot(targetGrid);
        else if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && PendingShots.Count > 0)
            PendingShots.RemoveAt(PendingShots.Count - 1);
    }

    private void QueueOrFireShot(TargetGrid targetGrid)
    {
        var cell = (TargetCursor[0], TargetCursor[1]);
        if (targetGrid.AlreadyShot(cell) || PendingShots.Contains(cell)) return;
        PendingShots.Add(cell);
        if (PendingShots.Count >= ShotsAllowed) FireShots();
    }

    private void FireShots()
    {
        var cells = PendingShots;
        PendingShots = new List<(int, int)>();
        _sounds.PlayLaunch();
        if (RoleValue == Role.Local)
        {
            ResolveLocalShots(cells);
        }
        else
        {
            var cellsArr = new JsonArray();
            foreach (var (r, c) in cells) cellsArr.Add(new JsonArray(JsonValue.Create(r), JsonValue.Create(c)));
            _net!.SendGameMessage(new JsonObject { ["type"] = "shot", ["cells"] = cellsArr });
        }
    }

    private void ResolveLocalShots(List<(int, int)> cells)
    {
        int defender = 1 - Attacker;
        var board = Boards[defender]!;
        var targetGrid = TargetGrids[Attacker]!;
        var messages = new List<string>();
        foreach (var (r, c) in cells)
        {
            var res = board.FireAt(r, c);
            targetGrid.Record(res.Cell, res.Outcome, res.ShipName, res.Sunk);
            messages.Add(DescribeResult(res));
            PlayResultSound(res.Outcome, res.Sunk, res.ShipName);
            if (res.Outcome == ShotOutcome.Hit)
                SpawnImpactExplosion(ownPanel: false, board.Rows, board.Cols, res.Cell.Row, res.Cell.Col, res.Sunk);
        }
        ResultMessage = string.Join("   ", messages);
        _resultTimer = ResultPause;
        if (board.AllSunk)
        {
            Winner = Attacker;
            _pendingGameOver = true;
            _sounds.PlayVictory();
        }
        State = GameState.ShotResult;
    }

    private void PlayResultSound(ShotOutcome outcome, bool sunk, string? shipName = null)
    {
        if (outcome == ShotOutcome.Miss) _sounds.PlaySplash();
        else if (sunk)
        {
            _sounds.PlaySunk();
#if DEBUG
            _sounds.PlaySunkVoice();
#else
            if (shipName == "Battleship") _sounds.PlaySunkVoice();
#endif
        }
        else _sounds.PlayHit();
    }

    private void SpawnImpactExplosion(bool ownPanel, int rows, int cols, int row, int col, bool sunk)
    {
        var pos = UI.BattleCellCenter(rows, cols, ownPanel, row, col);
        Explosions.Add(sunk
            ? new Explosion(pos, Constants.ShipSunkColor)
            : new Explosion(pos, Constants.HitColor, scale: 0.4f));
    }

    private void ResolveIncomingShot(List<(int, int)> cells)
    {
        var board = Boards[0]!;
        var results = new JsonArray();
        var wireResults = new List<JsonObject>();
        foreach (var (r, c) in cells)
        {
            var res = board.FireAt(r, c);
            var entry = new JsonObject
            {
                ["cell"] = new JsonArray(JsonValue.Create(res.Cell.Row), JsonValue.Create(res.Cell.Col)),
                ["result"] = res.Outcome == ShotOutcome.Hit ? "hit" : "miss",
                ["sunk"] = res.Sunk,
                ["ship"] = res.Outcome == ShotOutcome.Hit && Settings.RevealShipType ? res.ShipName : null,
            };
            results.Add(entry.DeepClone());
            wireResults.Add(entry);
            PlayResultSound(res.Outcome, res.Sunk, res.ShipName);
            if (res.Outcome == ShotOutcome.Hit)
                SpawnImpactExplosion(ownPanel: true, board.Rows, board.Cols, res.Cell.Row, res.Cell.Col, res.Sunk);
        }
        bool gameOver = board.AllSunk;
        _net!.SendGameMessage(new JsonObject { ["type"] = "shot_result", ["results"] = results, ["game_over"] = gameOver });
        if (gameOver)
        {
            Winner = 1; // opponent (attacker) wins
            _pendingGameOver = true;
            _sounds.PlayDefeat();
        }
        // I was defending; I become the next attacker. That's index 1 if I'm the
        // client, 0 if I'm the host - not always 1, regardless of which side
        // this code is running on.
        Attacker = RoleValue == Role.Client ? 1 : 0;
        EnterShotResultMessage(wireResults);
    }

    private void ApplyShotResult(List<JsonObject> results, bool opponentAllSunk)
    {
        var targetGrid = TargetGrids[0]!;
        foreach (var r in results)
        {
            var cellArr = r["cell"]!.AsArray();
            var cell = (cellArr[0]!.GetValue<int>(), cellArr[1]!.GetValue<int>());
            var outcome = r["result"]!.GetValue<string>() == "hit" ? ShotOutcome.Hit : ShotOutcome.Miss;
            string? ship = r["ship"]?.GetValue<string>();
            bool sunk = r["sunk"]!.GetValue<bool>();
            targetGrid.Record(cell, outcome, ship, sunk);
            PlayResultSound(outcome, sunk, ship);
            if (outcome == ShotOutcome.Hit)
                SpawnImpactExplosion(ownPanel: false, targetGrid.Rows, targetGrid.Cols, cell.Item1, cell.Item2, sunk);
        }
        if (opponentAllSunk)
        {
            Winner = 0;
            _pendingGameOver = true;
            _sounds.PlayVictory();
        }
        // I was attacking; my opponent becomes the next attacker - the opposite
        // of my own index, not always 1.
        Attacker = RoleValue == Role.Client ? 0 : 1;
        EnterShotResultMessage(results);
    }

    private static string DescribeResult(FireResult res)
    {
        if (res.Outcome == ShotOutcome.Miss) return "Miss.";
        if (res.Sunk) return res.ShipName != null ? $"Hit - {res.ShipName} sunk!" : "Hit - sunk!";
        return "Hit!";
    }

    private void EnterShotResultMessage(List<JsonObject> results)
    {
        var parts = new List<string>();
        foreach (var r in results)
        {
            string result = r["result"]!.GetValue<string>();
            bool sunk = r["sunk"]!.GetValue<bool>();
            string? ship = r["ship"]?.GetValue<string>();
            if (result != "hit") parts.Add("Miss.");
            else if (sunk) parts.Add(ship != null ? $"Hit - {ship} sunk!" : "Hit - sunk!");
            else parts.Add("Hit!");
        }
        ResultMessage = string.Join("   ", parts);
        _resultTimer = ResultPause;
        State = GameState.ShotResult;
    }

    private void HandleGameOver()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Enter))
        {
            if (RoleValue == Role.Local)
            {
                SettingsSelection = 0;
                State = GameState.Settings;
            }
            else
            {
                CancelNetwork();
            }
        }
        else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            if (RoleValue == Role.Local) State = GameState.ModeSelect;
            else CancelNetwork();
        }
    }

    // ----------------------------------------------------------------- update
    public void Update(float dt)
    {
        _sounds.Update();

        (RelayConnection?, string?)? pending;
        lock (_pendingConnectLock)
        {
            pending = _pendingConnectResult;
            _pendingConnectResult = null;
        }
        if (pending != null)
        {
            var (conn, err) = pending.Value;
            if (err != null)
            {
                NetErrorMessage = $"Could not connect: {err}";
                State = GameState.NetError;
            }
            else
            {
                _net = conn;
                if (_pendingRole == Role.Host)
                {
                    _net!.Send(new JsonObject { ["type"] = "host" });
                    NetStatusMessage = "Creating room...";
                    State = GameState.HostWaiting;
                }
                else
                {
                    _textInput = new TextInputWidget("Enter Room Code");
                    State = GameState.JoinEnterCode;
                }
            }
        }

        if (_net != null) PollNetwork();

        for (int i = Explosions.Count - 1; i >= 0; i--)
        {
            Explosions[i].Update(dt);
            if (Explosions[i].Done) Explosions.RemoveAt(i);
        }

        if (State == GameState.ShotResult)
        {
            _resultTimer -= dt;
            if (_resultTimer <= 0) AdvanceAfterResult();
        }

        if (State == GameState.StartBattle)
        {
            StartBattle();
        }
    }

    private void AdvanceAfterResult()
    {
        if (_pendingGameOver)
        {
            _pendingGameOver = false;
            State = GameState.GameOver;
            return;
        }

        if (RoleValue == Role.Local)
        {
            ActivePlayer = 1 - ActivePlayer;
            Attacker = ActivePlayer;
            TargetCursor = new[] { 0, 0 };
            PendingShots = new List<(int, int)>();
            UpdateShotsAllowed();
            string name = $"Player {ActivePlayer + 1}";
            GoPassDevice($"Pass to {name} - your turn to fire", GameState.Battle);
        }
        else
        {
            TargetCursor = new[] { 0, 0 };
            PendingShots = new List<(int, int)>();
            UpdateShotsAllowed();
            State = GameState.Battle;
        }
    }

    // ------------------------------------------------------------------- draw
    public void Draw()
    {
        switch (State)
        {
            case GameState.ModeSelect:
                UI.DrawModeSelect(ModeSelection);
                break;
            case GameState.NetConfig:
                Raylib.ClearBackground(Constants.Black);
                UI.DrawNetConfig(_textInput!);
                break;
            case GameState.NetConnecting:
            case GameState.JoinConnecting:
            case GameState.JoinWaiting:
                UI.DrawNetStatus(NetStatusMessage);
                break;
            case GameState.HostWaiting:
                UI.DrawHostWaiting(RoomCode);
                break;
            case GameState.JoinEnterCode:
                Raylib.ClearBackground(Constants.Black);
                UI.DrawJoinCodeEntry(_textInput!);
                break;
            case GameState.NetError:
                UI.DrawNetError(NetErrorMessage);
                break;
            case GameState.Settings:
                UI.DrawSettings(Settings, SettingsSelection, RoleValue);
                break;
            case GameState.PassDevice:
                UI.DrawPassDevice(PassDeviceMessage);
                break;
            case GameState.Placement:
                UI.DrawPlacement(CurrentBoard(), PlaceCursor, PlaceHorizontal, ActivePlayer, RoleValue);
                break;
            case GameState.PlacementWaiting:
                UI.DrawNetStatus(NetStatusMessage);
                break;
            case GameState.Battle:
            case GameState.ShotResult:
                UI.DrawBattle(this);
                break;
            case GameState.GameOver:
                UI.DrawGameOver(this);
                break;
            default:
                Raylib.ClearBackground(Constants.Black);
                break;
        }

        if (IsChatEligible()) UI.DrawChatBox(this);
    }
}
