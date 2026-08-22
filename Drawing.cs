using System.Numerics;
using Raylib_cs;

namespace Battleship;

/// Vector-monitor style primitives: everything is drawn as thin glowing lines instead
/// of filled shapes, built from layered passes (wide+dim halo down to a bright thin core).
public static class Drawing
{
    /// DrawTriangle only rasterizes one winding order (this raylib build silently
    /// discards the other), so compute the signed area and always pass vertices in
    /// whichever order actually renders - regardless of how the caller computed them.
    public static void FillTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        float cross = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (cross > 0)
            Raylib.DrawTriangle(a, c, b, color);
        else
            Raylib.DrawTriangle(a, b, c, color);
    }

    private static Color WithAlpha(Color c, int alpha) => new(c.R, c.G, c.B, alpha);

    /// A single glowing line segment: a wide dim halo under a bright thin core.
    public static void GlowLine(Vector2 a, Vector2 b, Color color, float coreWidth = 2f)
    {
        Raylib.DrawLineEx(a, b, coreWidth * 4.5f, WithAlpha(color, 20));
        Raylib.DrawLineEx(a, b, coreWidth * 2.5f, WithAlpha(color, 60));
        Raylib.DrawLineEx(a, b, coreWidth, WithAlpha(color, 255));
    }

    /// A closed loop of glowing lines connecting the given vertices in order.
    public static void GlowPolylineClosed(Color color, float coreWidth, params Vector2[] points)
    {
        for (int i = 0; i < points.Length; i++)
            GlowLine(points[i], points[(i + 1) % points.Length], color, coreWidth);
    }

    /// A glowing circle outline: concentric rings fading outward from a bright core ring.
    public static void GlowCircle(Vector2 center, float radius, Color color, float coreThickness = 2f)
    {
        Raylib.DrawCircleLinesV(center, radius + coreThickness * 3.5f, WithAlpha(color, 18));
        Raylib.DrawCircleLinesV(center, radius + coreThickness * 1.5f, WithAlpha(color, 55));
        Raylib.DrawCircleLinesV(center, radius, WithAlpha(color, 255));
    }

    /// A small glowing point.
    public static void GlowDot(Vector2 center, float radius, Color color)
    {
        Raylib.DrawCircleV(center, radius * 3f, WithAlpha(color, 25));
        Raylib.DrawCircleV(center, radius * 1.6f, WithAlpha(color, 90));
        Raylib.DrawCircleV(center, radius, WithAlpha(color, 255));
    }

    /// A filled convex polygon, fanned from its first point. Goes through FillTriangle
    /// so it renders correctly regardless of winding order - important here since ship
    /// silhouettes get mirrored/rotated between horizontal and vertical placement.
    public static void FillConvexPolygon(Color color, params Vector2[] points)
    {
        for (int i = 1; i < points.Length - 1; i++)
            FillTriangle(points[0], points[i], points[i + 1], color);
    }
}
