# battleship-cs

A 2-player Battleship game in C# (.NET 9, [Raylib-cs](https://github.com/ChrisDill/Raylib-cs)),
playable hotseat on one keyboard or over the internet. Same relationship to
`iBattleship` (the original Python/pygame prototype) as `gravwar-cs` has to
`pygravwar`.

## Run it

```bash
dotnet run -c Release
```

## Controls

- Arrow keys / `WASD` — move cursor (ship placement / target selection)
- `R` — rotate ship (during placement)
- `Enter` / `Space` — confirm / place ship / fire
- `Backspace` — undo last placed ship, or remove your last queued salvo shot
- `Tab` — auto-place your remaining fleet randomly
- `Esc` — back / cancel

## Rulesets

Chosen by the host on the settings screen before placement:

- **Travel Edition (5x9)** — rows A-E, columns 1-9, fleet of Carrier (5),
  Battleship (4), Submarine (3), and Patrol Boat (2).
- **Classic (10x10)** — rows A-J, columns 1-10, fleet of Carrier (5),
  Battleship (4), Cruiser (3), Submarine (3), and Destroyer (2).

Two more toggles:

- **Salvo Variant** — each turn you fire one shot per ship still afloat,
  instead of a single shot.
- **Reveal Ship Type on Hit** — off makes the game harder: hits/sinks are
  still announced, but not which ship was hit.

## Playing over the internet

One player **hosts**, the other **joins** with a short room code. Both
players' games connect *outward* to a small **relay server** that pairs
them up and forwards their messages, so neither player needs to configure
port-forwarding.

`RelayConnection.cs` is wire-compatible with `relay_server.py` — the same
Python relay used by `pygravwar` / `gravwar-cs`. A single deployed relay
instance can serve rooms for any of these games at once; it never looks at
message content, just pairs two connections and forwards bytes.

**1. Deploy the relay** (once, on a server with a public IP):

```bash
python relay_server.py 5555
```

Open port `5555` (or whatever port you choose) in that server's firewall.
Leave it running (`screen`/`tmux`, or a systemd service).

**2. Host a game**: choose *Host Network Game*, enter the relay's address
as `host:port` — saved locally so you won't need to retype it. Once
connected, the game shows a **room code** — share that with your opponent.
The host then picks the ruleset and variants on the settings screen; both
players place their fleets privately on their own screen.

**3. Join a game**: choose *Join Network Game*, enter the same relay
address, then the room code your friend gave you.

Each player's game is authoritative only over their own fleet — ship
placement never leaves your machine. Only shot coordinates and hit/miss/sunk
results cross the wire, the same as calling out shots across the table in
the physical game. If the connection drops, both players return to the menu.

Traffic between the game and the relay is plain, unencrypted TCP — fine for
casual play between friends, not for anything sensitive.

## Project layout

```
Program.cs             entry point / game loop
Battleship.csproj       Raylib-cs, .NET 9
Constants.cs             screen/board layout, colors, ruleset definitions
Ship.cs                   ship model (cells + hits)
Board.cs                   fleet placement, shot resolution, target-grid tracking
Game.cs                     state machine: mode select, networking, settings,
                            placement, battle, game over
UI.cs                        rendering for every screen
Drawing.cs                    vector-glow primitives (title text, etc.)
RelayConnection.cs             relay client transport - wire-compatible with relay_server.py
NetConfig.cs                    persisted relay server address (network_config.json)
TextInputWidget.cs                small text-entry widget (relay address / room code)
```

## Testing notes

Raylib reads real OS input state, so it can't be driven headlessly the way
the Python prototype's dummy-SDL-driver tests could. What *was* verified:

- Clean `dotnet build` with zero warnings/errors.
- The executable launches and stays running (no startup crash).
- A standalone harness drove two `RelayConnection` instances against the
  real `relay_server.py`, exchanging the exact `settings` / `shot` /
  `shot_result` JSON message shapes `Game.cs` sends, confirming full wire
  compatibility including null handling (`reveal_ship_type: false`
  correctly nulls out the `ship` field).
- The game logic (placement, turn alternation, salvo shot counts, sink/win
  detection) mirrors the Python prototype's `battleship/board.py` and
  `game.py`, which were exercised end-to-end via scripted simulations
  (full hotseat game, full networked game through the real relay).

You should still play a real game yourself to check feel and timing.
