using System.Collections.Generic;

namespace Battleship;

public class Ship
{
    public string Name;
    public List<(int Row, int Col)> Cells;
    public HashSet<(int Row, int Col)> Hits = new();

    public Ship(string name, List<(int Row, int Col)> cells)
    {
        Name = name;
        Cells = cells;
    }

    public int Length => Cells.Count;

    public void RegisterHit((int Row, int Col) cell)
    {
        if (Cells.Contains(cell)) Hits.Add(cell);
    }

    public bool IsSunk => Hits.Count >= Cells.Count;
}
