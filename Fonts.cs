using System;
using System.IO;
using Raylib_cs;

namespace Battleship;

/// Loads a proper UI font at runtime instead of relying on raylib's small bitmap
/// default font, which turns blocky and hard to read at the sizes this game uses
/// for grid labels and status text. We load a system font by path rather than
/// bundling a font file in the repo, since common UI fonts (Segoe UI, etc.) are
/// licensed for local use but not for redistribution.
public static class Fonts
{
    // Tried in order; first one found on this machine wins. Segoe UI is Windows'
    // standard UI font - clean, highly legible at small sizes. The Linux/macOS
    // entries are fallbacks so the game still looks reasonable off Windows.
    private static readonly string[] CandidatePaths =
    {
        @"C:\Windows\Fonts\segoeui.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/System/Library/Fonts/Supplemental/Arial.ttf",
    };

    private const int BaseSize = 96; // rasterized once at a large size, then scaled down for crisp text at any draw size

    public static Font Regular { get; private set; }

    private static bool _loadedCustomFont;

    public static void Load()
    {
        foreach (var path in CandidatePaths)
        {
            if (!File.Exists(path)) continue;
            try
            {
                var font = Raylib.LoadFontEx(path, BaseSize, null, 0);
                if (font.Texture.Id != 0)
                {
                    Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
                    Regular = font;
                    _loadedCustomFont = true;
                    return;
                }
            }
            catch (Exception) { /* try the next candidate */ }
        }
        Regular = Raylib.GetFontDefault();
    }

    public static void Unload()
    {
        if (_loadedCustomFont) Raylib.UnloadFont(Regular);
    }

    public static float SpacingFor(int fontSize) => fontSize / 10f;
}
