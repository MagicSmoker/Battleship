using Raylib_cs;
using Battleship;

Raylib.InitWindow(Constants.ScreenWidth, Constants.ScreenHeight, "Battleship");
Raylib.SetExitKey(KeyboardKey.Null); // Escape is used for in-game back-navigation, not app exit
Raylib.SetTargetFPS(Constants.Fps);
Fonts.Load();
Background.Load();

var game = new Game();

while (!Raylib.WindowShouldClose() && !game.ShouldQuit)
{
    float dt = System.Math.Min(Raylib.GetFrameTime(), 1f / 30f);

    game.HandleInput();
    game.Update(dt);

    Raylib.BeginDrawing();
    game.Draw();
    Raylib.EndDrawing();
}

game.Shutdown();
Fonts.Unload();
Background.Unload();
Raylib.CloseAudioDevice();
Raylib.CloseWindow();
