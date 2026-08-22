using System.Numerics;
using Raylib_cs;

namespace Battleship;

public class TextInputWidget
{
    private const string AllowedChars =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.:-_";

    public string Prompt;
    public string Value;
    public int MaxLength;
    public bool Done;
    public bool Cancelled;

    public TextInputWidget(string prompt, string initialValue = "", int maxLength = 64)
    {
        Prompt = prompt;
        Value = initialValue;
        MaxLength = maxLength;
    }

    public void Update()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.Enter))
        {
            Done = true;
            return;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            Cancelled = true;
            return;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && Value.Length > 0)
        {
            Value = Value[..^1];
        }

        int c;
        while ((c = Raylib.GetCharPressed()) != 0)
        {
            char ch = (char)c;
            if (AllowedChars.IndexOf(ch) >= 0 && Value.Length < MaxLength)
                Value += ch;
        }
    }

    public void Draw(Vector2 center, string helpText = "")
    {
        UI.DrawTextCentered(Prompt, (int)center.X, (int)center.Y - 66, UI.FontRegular, Constants.White);

        const int boxW = 420, boxH = 44;
        int boxX = (int)center.X - boxW / 2;
        int boxY = (int)center.Y - boxH / 2;
        Raylib.DrawRectangle(boxX, boxY, boxW, boxH, Constants.DarkGray);
        Raylib.DrawRectangleLines(boxX, boxY, boxW, boxH, Constants.Yellow);

        string cursor = ((int)(Raylib.GetTime() * 1000.0) / 400) % 2 == 0 ? "_" : "";
        UI.DrawText(Value + cursor, boxX + 14, boxY + boxH / 2 - UI.FontRegular / 2, UI.FontRegular, Constants.White);

        if (!string.IsNullOrEmpty(helpText))
            UI.DrawTextCentered(helpText, (int)center.X, (int)center.Y + 50, UI.FontSmall, Constants.Gray);
    }
}
