using Raylib_cs;

namespace Battleship;

public static class Constants
{
    public static int ScreenWidth = 1400;
    public static int ScreenHeight = 980;
    public const int Fps = 60;

    // Colors
    public static readonly Color Black = new(8, 8, 16, 255);
    public static readonly Color White = new(240, 240, 240, 255);
    public static readonly Color Red = new(220, 60, 60, 255);
    public static readonly Color Blue = new(70, 130, 220, 255);
    public static readonly Color Yellow = new(240, 200, 60, 255);
    public static readonly Color Green = new(80, 200, 120, 255);
    public static readonly Color Gray = new(100, 100, 110, 255);
    public static readonly Color DarkGray = new(40, 40, 48, 255);
    public static readonly Color Orange = new(240, 140, 40, 255);
    public static readonly Color Cyan = new(80, 220, 220, 255);

    public static readonly Color[] PlayerColors = { Blue, Red };

    // Board rendering
    public static readonly Color OceanColor = new(18, 40, 70, 255);
    public static readonly Color OceanGridLine = new(40, 80, 120, 255);
    public static readonly Color ShipColor = new(210, 215, 222, 255);
    public static readonly Color ShipSunkColor = new(140, 40, 40, 255);
    public static readonly Color HitColor = new(230, 70, 60, 255);
    public static readonly Color MissColor = new(220, 220, 230, 255);
    public static readonly Color CursorColor = Yellow;
    public static readonly Color CursorInvalidColor = Red;
    public static readonly Color SelectedShotColor = Yellow;

    public const int CellSize = 44;
    public const int CellGap = 3;
}

public record Ruleset(string Key, string Label, int Rows, int Cols, (string Name, int Length)[] Ships);

public static class Rulesets
{
    public static readonly Ruleset Travel = new(
        "travel", "Travel Edition (5x9)", 5, 9,
        new (string, int)[] { ("Carrier", 5), ("Battleship", 4), ("Submarine", 3), ("Patrol Boat", 2) });

    public static readonly Ruleset Classic = new(
        "classic", "Classic (10x10)", 10, 10,
        new (string, int)[] { ("Carrier", 5), ("Battleship", 4), ("Cruiser", 3), ("Submarine", 3), ("Destroyer", 2) });

    public static readonly Ruleset[] Order = { Travel, Classic };

    public static Ruleset ByKey(string key) => key == "classic" ? Classic : Travel;

    public const string DefaultKey = "classic";
    public const bool DefaultSalvo = false;
    public const bool DefaultRevealShipType = true;
}
