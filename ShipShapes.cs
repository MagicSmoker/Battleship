using System.Numerics;
using Raylib_cs;

namespace Battleship;

/// True side-profile ship silhouettes, one per ship name: a low hull sitting near
/// a waterline with superstructure (bridge/funnel/sail/mast/turrets) rising above
/// deck level - not a top-down plan view. Every ship renders in the same
/// battleship-gray; accents use darker/lighter shades of that same gray only.
public static class ShipShapes
{
    private static Color Shade(Color c, float factor)
    {
        byte R(byte v) => (byte)System.Math.Clamp((int)(v * factor), 0, 255);
        return new Color(R(c.R), R(c.G), R(c.B), c.A);
    }

    /// Maps ship-local (along, across) fractions - along 0=stern..1=bow,
    /// across 0=keel/waterline..1=high above deck - to a screen point, swapping
    /// axes for vertical placement so the same fractional layout works either way.
    private static Vector2 P(Rectangle b, bool horizontal, float along, float across)
    {
        return horizontal
            ? new Vector2(b.X + along * b.Width, b.Y + (1f - across) * b.Height)
            : new Vector2(b.X + across * b.Width, b.Y + (1f - along) * b.Height);
    }

    private static Rectangle Block(Rectangle b, bool horizontal, float alongMin, float alongMax, float acrossMin, float acrossMax)
    {
        var a = P(b, horizontal, alongMin, acrossMax);
        var c = P(b, horizontal, alongMax, acrossMin);
        float x = System.Math.Min(a.X, c.X), y = System.Math.Min(a.Y, c.Y);
        return new Rectangle(x, y, System.Math.Abs(c.X - a.X), System.Math.Abs(c.Y - a.Y));
    }

    private static void Outline(Vector2[] points, Color color)
    {
        for (int i = 0; i < points.Length; i++)
            Raylib.DrawLineEx(points[i], points[(i + 1) % points.Length], 1.4f, color);
    }

    private static void Mast(Rectangle b, bool horizontal, float along, float fromAcross, float toAcross, Color color, float thickness = 2f)
    {
        Raylib.DrawLineEx(P(b, horizontal, along, fromAcross), P(b, horizontal, along, toAcross), thickness, color);
    }

    private static void Barrel(Rectangle b, bool horizontal, float along, float across, float length, Color color)
    {
        Raylib.DrawLineEx(P(b, horizontal, along, across), P(b, horizontal, along + length, across), 2f, color);
    }

    /// Hull sitting low with a flat deck line and a forward-raked pointed bow -
    /// the classic warship profile. Returns the deck height (top of hull).
    private static float Hull(Rectangle b, bool horizontal, Color color, float freeboard, float bowStart = 0.72f)
    {
        const float keel = 0.07f;
        float deck = keel + freeboard;
        var pts = new[]
        {
            P(b, horizontal, 0.04f, keel + freeboard * 0.3f),
            P(b, horizontal, 0.04f, deck),
            P(b, horizontal, bowStart, deck),
            P(b, horizontal, 0.96f, keel + freeboard * 0.42f),
            P(b, horizontal, bowStart, keel),
        };
        Drawing.FillConvexPolygon(color, pts);
        Outline(pts, Shade(color, 0.55f));

        // A faint shadow below the waterline, to seat the hull in the water.
        var shadow = Block(b, horizontal, 0.08f, bowStart, 0f, keel);
        Raylib.DrawRectangleRec(shadow, Shade(color, 0.3f) with { A = 90 });

        return deck;
    }

    /// Smooth low cigar hull for the submarine - both ends taper, no flat stern.
    private static float LensHull(Rectangle b, bool horizontal, Color color, float freeboard = 0.20f)
    {
        const float keel = 0.05f;
        float deck = keel + freeboard;
        float mid = keel + freeboard * 0.5f;
        var pts = new[]
        {
            P(b, horizontal, 0.08f, mid),
            P(b, horizontal, 0.24f, deck),
            P(b, horizontal, 0.74f, deck),
            P(b, horizontal, 0.93f, mid),
            P(b, horizontal, 0.74f, keel),
            P(b, horizontal, 0.24f, keel),
        };
        Drawing.FillConvexPolygon(color, pts);
        Outline(pts, Shade(color, 0.55f));

        var shadow = Block(b, horizontal, 0.10f, 0.90f, 0f, keel);
        Raylib.DrawRectangleRec(shadow, Shade(color, 0.3f) with { A = 90 });

        return deck;
    }

    public static void Draw(Rectangle bounds, bool horizontal, string shipName, Color baseColor)
    {
        var dark = Shade(baseColor, 0.68f);
        var darker = Shade(baseColor, 0.5f);

        switch (shipName)
        {
            case "Carrier":
            {
                float deck = Hull(bounds, horizontal, baseColor, 0.30f, bowStart: 0.80f);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.60f, 0.74f, deck, deck + 0.24f), darker); // island
                Mast(bounds, horizontal, 0.65f, deck + 0.24f, deck + 0.40f, darker);
                Mast(bounds, horizontal, 0.69f, deck + 0.24f, deck + 0.36f, darker);
                break;
            }

            case "Battleship":
            {
                float deck = Hull(bounds, horizontal, baseColor, 0.30f);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.42f, 0.56f, deck, deck + 0.34f), darker); // bridge
                Mast(bounds, horizontal, 0.49f, deck + 0.34f, deck + 0.48f, darker);
                foreach (float t in new[] { 0.20f, 0.78f })
                {
                    Raylib.DrawCircleV(P(bounds, horizontal, t, deck + 0.06f), ShortDim(bounds, horizontal) * 0.11f, darker);
                    Barrel(bounds, horizontal, t, deck + 0.06f, t < 0.5f ? -0.10f : 0.10f, darker);
                }
                break;
            }

            case "Cruiser":
            {
                float deck = Hull(bounds, horizontal, baseColor, 0.28f);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.45f, 0.58f, deck, deck + 0.26f), darker); // tower
                Mast(bounds, horizontal, 0.51f, deck + 0.26f, deck + 0.40f, darker);
                Raylib.DrawCircleV(P(bounds, horizontal, 0.22f, deck + 0.05f), ShortDim(bounds, horizontal) * 0.10f, darker);
                Barrel(bounds, horizontal, 0.22f, deck + 0.05f, -0.10f, darker);
                break;
            }

            case "Submarine":
            {
                float deck = LensHull(bounds, horizontal, baseColor);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.44f, 0.56f, deck, deck + 0.55f), darker); // sail
                Mast(bounds, horizontal, 0.50f, deck + 0.55f, deck + 0.75f, darker, 1.6f); // periscope
                break;
            }

            case "Destroyer":
            {
                float deck = Hull(bounds, horizontal, baseColor, 0.26f);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.40f, 0.52f, deck, deck + 0.16f), darker); // small bridge
                Mast(bounds, horizontal, 0.46f, deck + 0.16f, deck + 0.42f, darker);
                break;
            }

            case "Patrol Boat":
            default:
            {
                float deck = Hull(bounds, horizontal, baseColor, 0.24f, bowStart: 0.68f);
                Raylib.DrawRectangleRec(Block(bounds, horizontal, 0.38f, 0.58f, deck, deck + 0.16f), darker); // cabin
                break;
            }
        }
    }

    private static float ShortDim(Rectangle b, bool horizontal) => horizontal ? b.Height : b.Width;
}
