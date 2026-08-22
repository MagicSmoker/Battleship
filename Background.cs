using System;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace Battleship;

/// The menu/lobby backdrop photo - drawn full-bleed, dimmed, and feathered into
/// the black background at every edge so it reads as atmosphere behind the UI
/// rather than a pasted rectangle. Only used on the start screen and lobby
/// screens; gameplay screens (placement/battle) stay plain for readability.
public static class Background
{
    private static Texture2D _texture;
    private static bool _loaded;

    public static bool IsLoaded => _loaded;

    public static void Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "background.png");
        if (!File.Exists(path)) return;
        var tex = Raylib.LoadTexture(path);
        if (!Raylib.IsTextureValid(tex)) return;
        Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
        _texture = tex;
        _loaded = true;
    }

    public static void Unload()
    {
        if (_loaded) Raylib.UnloadTexture(_texture);
    }

    public static void Draw()
    {
        if (!_loaded) return;

        float texAspect = (float)_texture.Width / _texture.Height;
        float screenAspect = (float)Constants.ScreenWidth / Constants.ScreenHeight;

        Rectangle src;
        if (texAspect > screenAspect)
        {
            float cropWidth = _texture.Height * screenAspect;
            src = new Rectangle((_texture.Width - cropWidth) / 2f, 0, cropWidth, _texture.Height);
        }
        else
        {
            float cropHeight = _texture.Width / screenAspect;
            src = new Rectangle(0, (_texture.Height - cropHeight) / 2f, _texture.Width, cropHeight);
        }

        var dest = new Rectangle(0, 0, Constants.ScreenWidth, Constants.ScreenHeight);
        Raylib.DrawTexturePro(_texture, src, dest, Vector2.Zero, 0f, new Color(255, 255, 255, 78));

        var bg = Constants.Black;
        var bgOpaque = new Color(bg.R, bg.G, bg.B, (byte)255);
        var bgClear = new Color(bg.R, bg.G, bg.B, (byte)0);

        const int fadeV = 260;
        const int fadeH = 340;
        Raylib.DrawRectangleGradientV(0, 0, Constants.ScreenWidth, fadeV, bgOpaque, bgClear);
        Raylib.DrawRectangleGradientV(0, Constants.ScreenHeight - fadeV, Constants.ScreenWidth, fadeV, bgClear, bgOpaque);
        Raylib.DrawRectangleGradientH(0, 0, fadeH, Constants.ScreenHeight, bgOpaque, bgClear);
        Raylib.DrawRectangleGradientH(Constants.ScreenWidth - fadeH, 0, fadeH, Constants.ScreenHeight, bgClear, bgOpaque);
    }
}
