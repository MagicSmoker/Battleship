using System.Numerics;
using Raylib_cs;

namespace Battleship;

public static class UI
{
    public const int FontSmall = 16;
    public const int FontRegular = 22;
    public const int FontBig = 48;

    private static Vector2 MeasureText(string text, int fontSize) =>
        Raylib.MeasureTextEx(Fonts.Regular, text, fontSize, Fonts.SpacingFor(fontSize));

    public static void DrawText(string text, int x, int y, int fontSize, Color color) =>
        Raylib.DrawTextEx(Fonts.Regular, text, new Vector2(x, y), fontSize, Fonts.SpacingFor(fontSize), color);

    public static void DrawTextCentered(string text, int centerX, int y, int fontSize, Color color)
    {
        int x = centerX - (int)MeasureText(text, fontSize).X / 2;
        DrawText(text, x, y, fontSize, color);
    }

    private static Color WithAlpha(Color c, int alpha) => new(c.R, c.G, c.B, alpha);

    /// A soft halo behind the bright core text - the "phosphor bloom" look for titles.
    public static void DrawTextGlow(string text, int centerX, int y, int fontSize, Color color)
    {
        int x = centerX - (int)MeasureText(text, fontSize).X / 2;
        var halo = WithAlpha(color, 70);
        (int dx, int dy)[] offsets = { (-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, -1), (-1, 1), (1, 1) };
        foreach (var (dx, dy) in offsets)
            DrawText(text, x + dx, y + dy, fontSize, halo);
        DrawText(text, x, y, fontSize, color);
    }

    // ------------------------------------------------------------------ menus
    public static readonly string[] ModeOptions = { "Local (Hotseat) Game", "Host Network Game", "Join Network Game" };

    public static void DrawModeSelect(int selection)
    {
        Raylib.ClearBackground(Constants.Black);
        Background.Draw();
        DrawTextGlow("BATTLESHIP", Constants.ScreenWidth / 2, 136, FontBig, Constants.Yellow);
        DrawTextCentered("The Classic Naval Combat Game", Constants.ScreenWidth / 2, 190, 42, Constants.Gray);

        int y = 380;
        for (int i = 0; i < ModeOptions.Length; i++)
        {
            bool selected = i == selection;
            var color = selected ? Constants.Yellow : Constants.White;
            string prefix = selected ? "> " : "  ";
            DrawTextCentered(prefix + ModeOptions[i], Constants.ScreenWidth / 2, y, FontRegular, color);
            y += 50;
        }

        DrawTextCentered("Up/Down to select, Enter to confirm, Esc to quit",
            Constants.ScreenWidth / 2, Constants.ScreenHeight - 60, FontSmall, Constants.Gray);
    }

    public static void DrawNetConfig(TextInputWidget textInput)
    {
        Background.Draw();
        textInput.Draw(new Vector2(Constants.ScreenWidth / 2f, Constants.ScreenHeight / 2f),
            "Enter to connect, Esc to go back");
    }

    public static void DrawNetStatus(string message)
    {
        Raylib.ClearBackground(Constants.Black);
        Background.Draw();
        DrawTextCentered(message, Constants.ScreenWidth / 2, Constants.ScreenHeight / 2, FontRegular, Constants.White);
    }

    public static void DrawHostWaiting(string? roomCode)
    {
        Raylib.ClearBackground(Constants.Black);
        Background.Draw();
        int cy = Constants.ScreenHeight / 2;
        DrawTextCentered("Room created! Share this code with your opponent:",
            Constants.ScreenWidth / 2, cy - 80, FontRegular, Constants.White);
        string codeText = string.IsNullOrEmpty(roomCode) ? "...." : roomCode;
        DrawTextGlow(codeText, Constants.ScreenWidth / 2, cy - 24, FontBig, Constants.Yellow);
        DrawTextCentered("Waiting for opponent to join... (Esc to cancel)",
            Constants.ScreenWidth / 2, cy + 80, FontSmall, Constants.Gray);
    }

    public static void DrawJoinCodeEntry(TextInputWidget textInput)
    {
        Background.Draw();
        textInput.Draw(new Vector2(Constants.ScreenWidth / 2f, Constants.ScreenHeight / 2f),
            "Enter the 4-character room code, Esc to go back");
    }

    public static void DrawNetError(string message)
    {
        Raylib.ClearBackground(Constants.Black);
        Background.Draw();
        int cy = Constants.ScreenHeight / 2;
        DrawTextGlow("Connection Lost", Constants.ScreenWidth / 2, cy - 60, FontBig, Constants.Red);
        DrawTextCentered(message, Constants.ScreenWidth / 2, cy, FontRegular, Constants.White);
        DrawTextCentered("Press Enter or Esc to return to the menu",
            Constants.ScreenWidth / 2, cy + 60, FontRegular, Constants.Gray);
    }

    private static readonly string[] SettingsLabels = { "Ruleset", "Salvo Variant", "Reveal Ship Type on Hit" };

    public static void DrawSettings(GameSettings settings, int selection, Role role)
    {
        Raylib.ClearBackground(Constants.Black);
        Background.Draw();
        DrawTextGlow("Game Settings", Constants.ScreenWidth / 2, 140, FontBig, Constants.Yellow);

        if (role == Role.Client)
        {
            DrawTextCentered("Waiting for host to choose settings...",
                Constants.ScreenWidth / 2, Constants.ScreenHeight / 2, FontRegular, Constants.White);
            return;
        }

        var ruleset = Rulesets.ByKey(settings.RulesetKey);
        string[] values =
        {
            $"{ruleset.Label} ({ruleset.Ships.Length} ships)",
            settings.Salvo ? "ON" : "OFF",
            settings.RevealShipType ? "ON" : "OFF",
        };

        int y = 320;
        for (int i = 0; i < SettingsLabels.Length; i++)
        {
            bool selected = i == selection;
            var color = selected ? Constants.Yellow : Constants.White;
            string prefix = selected ? "> " : "  ";
            string text = selected ? $"{prefix}{SettingsLabels[i]}: < {values[i]} >" : $"{prefix}{SettingsLabels[i]}: {values[i]}";
            DrawTextCentered(text, Constants.ScreenWidth / 2, y + i * 56, FontRegular, color);
        }

        var fleetLabels = new string[ruleset.Ships.Length];
        for (int i = 0; i < ruleset.Ships.Length; i++)
            fleetLabels[i] = $"{ruleset.Ships[i].Name} ({ruleset.Ships[i].Length})";
        DrawTextCentered("Fleet: " + string.Join(", ", fleetLabels),
            Constants.ScreenWidth / 2, y + SettingsLabels.Length * 56 + 30, FontSmall, Constants.Gray);

        string startHint = role == Role.Local ? "Enter to start" : "F1 to start";
        DrawTextCentered($"Up/Down to select, Left/Right to change, {startHint}, Esc to cancel",
            Constants.ScreenWidth / 2, Constants.ScreenHeight - 150, FontSmall, Constants.Gray);
    }

    private static void DrawCheckbox(int x, int y, string label, bool isChecked)
    {
        var box = new Rectangle(x, y, 16, 16);
        Raylib.DrawRectangleLinesEx(box, 1.5f, Constants.White);
        if (isChecked)
            Raylib.DrawRectangleRec(new Rectangle(x + 3, y + 3, 10, 10), Constants.Yellow);
        DrawText(label, x + 24, y - 2, FontSmall, isChecked ? Constants.Yellow : Constants.White);
    }

    /// Lobby chat: a scrollback of the last few lines above an always-active
    /// input bar, plus a personal (not synced to the opponent) voice-gender
    /// preference for reading their messages aloud. Enter sends; typed characters
    /// accumulate directly (no separate "focus" key) since the only other
    /// bindings on lobby screens are arrows, F1/F2, and Esc, none of which
    /// collide with typing.
    public static void DrawChatBox(Game game)
    {
        const int barH = 34;
        int barY = Constants.ScreenHeight - barH - 20;
        int barW = 760;
        int barX = (Constants.ScreenWidth - barW) / 2;

        const int maxLines = 4;
        var log = game.ChatLog;
        int shown = System.Math.Min(maxLines, log.Count);
        int logTop = barY - shown * 20 - 8;
        for (int i = 0; i < shown; i++)
        {
            string line = log[log.Count - shown + i];
            DrawTextCentered(line, Constants.ScreenWidth / 2, logTop + i * 20, FontSmall, Constants.White);
        }

        var barRect = new Rectangle(barX, barY, barW, barH);
        Raylib.DrawRectangleRec(barRect, Constants.DarkGray);
        Raylib.DrawRectangleLinesEx(barRect, 2, Constants.Yellow);

        string cursor = ((int)(Raylib.GetTime() * 1000.0) / 400) % 2 == 0 ? "_" : "";
        string content = string.IsNullOrEmpty(game.ChatInput) && shown == 0
            ? "Type to chat, Enter to send"
            : game.ChatInput + cursor;
        var color = string.IsNullOrEmpty(game.ChatInput) && shown == 0 ? Constants.Gray : Constants.White;
        DrawTextCentered(content, Constants.ScreenWidth / 2, barY + barH / 2 - FontSmall / 2, FontSmall, color);

        int panelX = barX + barW + 24;
        DrawText("My Voice (F2)", panelX, barY - 20, FontSmall, Constants.Gray);
        DrawCheckbox(panelX, barY + 2, "Male", game.MyVoiceMale);
        DrawCheckbox(panelX, barY + 20, "Female", !game.MyVoiceMale);
    }

    public static void DrawPassDevice(string message)
    {
        Raylib.ClearBackground(Constants.Black);
        int cy = Constants.ScreenHeight / 2;
        DrawTextGlow(message, Constants.ScreenWidth / 2, cy - 30, FontBig, Constants.Yellow);
        DrawTextCentered("Make sure your opponent looks away, then press Enter",
            Constants.ScreenWidth / 2, cy + 40, FontRegular, Constants.White);
    }

    // ------------------------------------------------------------------ grids
    public static (int w, int h) GridPixelSize(int rows, int cols)
    {
        int w = cols * (Constants.CellSize + Constants.CellGap) + Constants.CellGap + 40;
        int h = rows * (Constants.CellSize + Constants.CellGap) + Constants.CellGap + 40;
        return (w, h);
    }

    public static Rectangle CellRect((int x, int y) origin, int row, int col)
    {
        float x = origin.x + 40 + col * (Constants.CellSize + Constants.CellGap);
        float y = origin.y + 40 + row * (Constants.CellSize + Constants.CellGap);
        return new Rectangle(x, y, Constants.CellSize, Constants.CellSize);
    }

    private static Rectangle Inflate(Rectangle r, float dx, float dy) =>
        new(r.X - dx / 2, r.Y - dy / 2, r.Width + dx, r.Height + dy);

    public static void DrawGridLabels((int x, int y) origin, int rows, int cols)
    {
        for (int c = 0; c < cols; c++)
        {
            string label = (c + 1).ToString();
            int x = origin.x + 40 + c * (Constants.CellSize + Constants.CellGap) + Constants.CellSize / 2;
            DrawTextCentered(label, x, origin.y + 18 - FontSmall / 2, FontSmall, Constants.Gray);
        }
        for (int r = 0; r < rows; r++)
        {
            string letter = ((char)('A' + r)).ToString();
            int y = origin.y + 40 + r * (Constants.CellSize + Constants.CellGap) + Constants.CellSize / 2;
            DrawTextCentered(letter, origin.x + 18, y - FontSmall / 2, FontSmall, Constants.Gray);
        }
    }

    public static void DrawEmptyGrid((int x, int y) origin, int rows, int cols)
    {
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                var rect = CellRect(origin, r, c);
                Raylib.DrawRectangleRec(rect, Constants.OceanColor);
                Raylib.DrawRectangleLinesEx(rect, 1, Constants.OceanGridLine);
            }
        }
    }

    /// Bounding rect spanning a ship's full length, from its first cell to its last.
    private static (Rectangle bounds, bool horizontal) ShipBounds((int x, int y) origin, Ship ship)
    {
        var first = ship.Cells[0];
        var last = ship.Cells[^1];
        bool horizontal = first.Row == last.Row;
        var a = CellRect(origin, first.Row, first.Col);
        var b = CellRect(origin, last.Row, last.Col);
        float x = System.Math.Min(a.X, b.X), y = System.Math.Min(a.Y, b.Y);
        float w = System.Math.Abs(b.X - a.X) + Constants.CellSize;
        float h = System.Math.Abs(b.Y - a.Y) + Constants.CellSize;
        return (Inflate(new Rectangle(x, y, w, h), -8, -8), horizontal);
    }

    /// Ocean grid: your ships, and the opponent's hits/misses against you.
    public static void DrawOwnBoard((int x, int y) origin, Board board)
    {
        DrawEmptyGrid(origin, board.Rows, board.Cols);
        foreach (var ship in board.Ships)
        {
            var color = ship.IsSunk ? Constants.ShipSunkColor : Constants.ShipColor;
            var (bounds, horizontal) = ShipBounds(origin, ship);
            ShipShapes.Draw(bounds, horizontal, ship.Name, color);
        }
        foreach (var cell in board.ShotsReceived)
        {
            var rect = CellRect(origin, cell.Item1, cell.Item2);
            var center = new Vector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            if (board.Occupied.ContainsKey(cell))
                Raylib.DrawCircleV(center, Constants.CellSize / 5f, Constants.HitColor);
            else
                Raylib.DrawCircleLinesV(center, Constants.CellSize / 6f, Constants.MissColor);
        }
    }

    /// Radar grid: your shots against the opponent, fog of war otherwise.
    public static void DrawTargetGridBoard((int x, int y) origin, int rows, int cols, TargetGrid targetGrid)
    {
        DrawEmptyGrid(origin, rows, cols);
        foreach (var (cell, outcome) in targetGrid.State)
        {
            var rect = CellRect(origin, cell.Item1, cell.Item2);
            var center = new Vector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            if (outcome == ShotOutcome.Hit)
                Raylib.DrawCircleV(center, Constants.CellSize / 5f, Constants.HitColor);
            else
                Raylib.DrawCircleLinesV(center, Constants.CellSize / 6f, Constants.MissColor);
        }
    }

    /// A vertical key showing each ship's silhouette next to its name, so the
    /// gray hull shapes on the board are identifiable at a glance.
    public static void DrawFleetLegend(int x, int y, int maxWidth, (string Name, int Length)[] ships)
    {
        DrawTextCentered("FLEET", x + maxWidth / 2, y, FontSmall, Constants.Gray);
        int iconW = System.Math.Clamp(maxWidth - 12, 40, 110);
        const int iconH = 26;
        int rowY = y + 26;
        foreach (var (name, _) in ships)
        {
            var bounds = new Rectangle(x + (maxWidth - iconW) / 2f, rowY, iconW, iconH);
            ShipShapes.Draw(bounds, true, name, Constants.ShipColor);
            rowY += iconH + 6;
            DrawTextCentered(name, x + maxWidth / 2, rowY, FontSmall, Constants.White);
            rowY += FontSmall + 14;
        }
    }

    public static void DrawPlacementPreview((int x, int y) origin, Board board, int[] cursor, bool horizontal, int shipLength)
    {
        int row = cursor[0], col = cursor[1];
        var cells = Board.ShipCells(row, col, shipLength, horizontal);
        bool valid = board.CanPlace(row, col, shipLength, horizontal);
        var color = valid ? Constants.CursorColor : Constants.CursorInvalidColor;
        foreach (var cell in cells)
        {
            if (!board.InBounds(cell.Row, cell.Col)) continue;
            var rect = Inflate(CellRect(origin, cell.Row, cell.Col), -4, -4);
            Raylib.DrawRectangleRoundedLinesEx(rect, 0.2f, 4, 3, color);
        }
    }

    public static void DrawCursor((int x, int y) origin, int[] cursor, Color? colorOverride = null)
    {
        var color = colorOverride ?? Constants.CursorColor;
        var rect = Inflate(CellRect(origin, cursor[0], cursor[1]), -4, -4);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.2f, 4, 3, color);
    }

    // ------------------------------------------------------------------ placement
    public static void DrawPlacement(Board board, int[] cursor, bool horizontal, int activePlayer, Role role)
    {
        Raylib.ClearBackground(Constants.Black);
        string title = role == Role.Local ? $"Player {activePlayer + 1}: Place Your Fleet" : "Place Your Fleet";
        DrawTextGlow(title, Constants.ScreenWidth / 2, 40, FontBig, Constants.Yellow);

        var (gridW, gridH) = GridPixelSize(board.Rows, board.Cols);
        var origin = ((Constants.ScreenWidth - gridW) / 2, 130);
        DrawGridLabels(origin, board.Rows, board.Cols);
        DrawOwnBoard(origin, board);

        int legendX = origin.Item1 + gridW + 30;
        DrawFleetLegend(legendX, origin.Item2, Constants.ScreenWidth - legendX - 20, board.FleetSpec);

        var next = board.NextShipToPlace();
        string status;
        if (next is { } n)
        {
            DrawPlacementPreview(origin, board, cursor, horizontal, n.Length);
            status = $"Placing: {n.Name} ({n.Length} cells) - orientation: {(horizontal ? "Horizontal" : "Vertical")}";
        }
        else
        {
            status = "Fleet placed! Press Enter to confirm.";
        }

        int infoY = origin.Item2 + gridH + 30;
        DrawTextCentered(status, Constants.ScreenWidth / 2, infoY, FontRegular, Constants.White);

        if (board.Ships.Count < board.FleetSpec.Length)
        {
            var remaining = new System.Collections.Generic.List<string>();
            for (int i = board.Ships.Count; i < board.FleetSpec.Length; i++)
                remaining.Add(board.FleetSpec[i].Name);
            DrawTextCentered("Remaining: " + string.Join(", ", remaining),
                Constants.ScreenWidth / 2, infoY + 30, FontSmall, Constants.Gray);
        }

        DrawTextCentered("Arrows: move   R: rotate   Enter: place   Backspace: undo   Tab: auto-place rest   Esc: quit",
            Constants.ScreenWidth / 2, Constants.ScreenHeight - 40, FontSmall, Constants.Gray);
    }

    /// The shared own-board / target-grid layout used by the battle screen -
    /// exposed so Game.cs can translate a sunk ship's cell into a screen point
    /// for spawning an explosion there.
    public static ((int x, int y) ownOrigin, (int x, int y) targetOrigin, int gridW, int gridH) BattleLayout(int rows, int cols)
    {
        var (gridW, gridH) = GridPixelSize(rows, cols);
        const int gap = 60;
        int totalW = gridW * 2 + gap;
        int leftX = (Constants.ScreenWidth - totalW) / 2;
        return ((leftX, 140), (leftX + gridW + gap, 140), gridW, gridH);
    }

    public static Vector2 BattleCellCenter(int rows, int cols, bool ownPanel, int row, int col)
    {
        var layout = BattleLayout(rows, cols);
        var origin = ownPanel ? layout.ownOrigin : layout.targetOrigin;
        var rect = CellRect(origin, row, col);
        return new Vector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    // ------------------------------------------------------------------ battle
    public static void DrawBattle(Game game)
    {
        Raylib.ClearBackground(Constants.Black);
        int active = game.ActivePlayer;
        var board = game.Boards[active]!;
        var targetGrid = game.RoleValue == Role.Local ? game.TargetGrids[active]! : game.TargetGrids[0]!;
        bool myTurn = game.IsMyTurn();

        var (ownOrigin, targetOrigin, gridW, gridH) = BattleLayout(board.Rows, board.Cols);

        string title;
        if (game.RoleValue == Role.Local) title = $"Player {active + 1}'s Turn";
        else if (myTurn) title = "Your Turn - Take Aim!";
        else title = "Opponent's Turn - Waiting...";
        var titleColor = myTurn ? Constants.Yellow : Constants.Gray;
        DrawTextGlow(title, Constants.ScreenWidth / 2, 40, FontBig, titleColor);

        DrawTextCentered("Your Ocean", ownOrigin.Item1 + gridW / 2, ownOrigin.Item2 - 20, FontRegular, Constants.White);
        DrawGridLabels(ownOrigin, board.Rows, board.Cols);
        DrawOwnBoard(ownOrigin, board);

        DrawTextCentered("Target Grid", targetOrigin.Item1 + gridW / 2, targetOrigin.Item2 - 20, FontRegular, Constants.White);
        DrawGridLabels(targetOrigin, board.Rows, board.Cols);
        DrawTargetGridBoard(targetOrigin, board.Rows, board.Cols, targetGrid);

        int legendX = targetOrigin.Item1 + gridW + 24;
        DrawFleetLegend(legendX, targetOrigin.Item2, Constants.ScreenWidth - legendX - 12, board.FleetSpec);

        foreach (var explosion in game.Explosions) explosion.Draw();

        if (game.State == GameState.Battle && myTurn)
        {
            DrawCursor(targetOrigin, game.TargetCursor);
            foreach (var cell in game.PendingShots)
            {
                var rect = Inflate(CellRect(targetOrigin, cell.Item1, cell.Item2), -10, -10);
                Raylib.DrawRectangleRounded(rect, 0.15f, 4, Constants.SelectedShotColor);
            }
        }

        int bottomY = ownOrigin.Item2 + gridH + 30;
        if (game.State == GameState.ShotResult)
        {
            DrawTextCentered(game.ResultMessage, Constants.ScreenWidth / 2, bottomY, FontRegular, Constants.White);
        }
        else if (game.State == GameState.Battle && myTurn)
        {
            string status = game.ShotsAllowed > 1
                ? $"Salvo: select {game.ShotsAllowed} targets ({game.PendingShots.Count}/{game.ShotsAllowed} chosen)"
                : "Arrows: aim   Enter: fire";
            DrawTextCentered(status, Constants.ScreenWidth / 2, bottomY, FontRegular, Constants.White);
        }

        string afloatText = $"Ships afloat - You: {board.ShipsAfloat}/{board.FleetSpec.Length}   |   Esc: quit to menu";
        DrawTextCentered(afloatText, Constants.ScreenWidth / 2, Constants.ScreenHeight - 30, FontSmall, Constants.Gray);
    }

    // ------------------------------------------------------------------ gameover
    public static void DrawGameOver(Game game)
    {
        Raylib.ClearBackground(Constants.Black);
        string text;
        Color color;
        if (game.RoleValue == Role.Local)
        {
            text = $"Player {game.Winner + 1} Wins!";
            color = Constants.PlayerColors[game.Winner];
        }
        else
        {
            bool won = game.Winner == 0;
            text = won ? "You Win!" : "You Lose!";
            color = won ? Constants.Green : Constants.Red;
        }
        DrawTextGlow(text, Constants.ScreenWidth / 2, Constants.ScreenHeight / 2 - 60, FontBig, color);

        string prompt = game.RoleValue == Role.Local
            ? "Press Enter to play again, Esc for menu"
            : "Press Enter or Esc to return to the menu";
        DrawTextCentered(prompt, Constants.ScreenWidth / 2, Constants.ScreenHeight / 2 + 20, FontRegular, Constants.White);
    }
}
