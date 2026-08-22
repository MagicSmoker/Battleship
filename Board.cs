using System.Collections.Generic;
using System.Linq;

namespace Battleship;

public enum ShotOutcome { Miss, Hit }

public class FireResult
{
    public (int Row, int Col) Cell;
    public ShotOutcome Outcome;
    public string? ShipName;
    public bool Sunk;
}

/// One player's fleet: placement, incoming-shot resolution, sink tracking.
public class Board
{
    public int Rows;
    public int Cols;
    public (string Name, int Length)[] FleetSpec;
    public List<Ship> Ships = new();
    public Dictionary<(int, int), int> Occupied = new();
    public HashSet<(int, int)> ShotsReceived = new();

    public Board(int rows, int cols, (string Name, int Length)[] fleetSpec)
    {
        Rows = rows;
        Cols = cols;
        FleetSpec = fleetSpec;
    }

    public bool InBounds(int row, int col) => row >= 0 && row < Rows && col >= 0 && col < Cols;

    public static List<(int Row, int Col)> ShipCells(int row, int col, int length, bool horizontal)
    {
        var cells = new List<(int, int)>(length);
        for (int i = 0; i < length; i++)
            cells.Add(horizontal ? (row, col + i) : (row + i, col));
        return cells;
    }

    public bool CanPlace(int row, int col, int length, bool horizontal)
    {
        foreach (var cell in ShipCells(row, col, length, horizontal))
        {
            if (!InBounds(cell.Row, cell.Col)) return false;
            if (Occupied.ContainsKey(cell)) return false;
        }
        return true;
    }

    public bool PlaceShip(string name, int row, int col, int length, bool horizontal)
    {
        if (!CanPlace(row, col, length, horizontal)) return false;
        var cells = ShipCells(row, col, length, horizontal);
        var ship = new Ship(name, cells);
        int index = Ships.Count;
        Ships.Add(ship);
        foreach (var cell in cells) Occupied[cell] = index;
        return true;
    }

    public void RemoveLastShip()
    {
        if (Ships.Count == 0) return;
        var ship = Ships[^1];
        Ships.RemoveAt(Ships.Count - 1);
        foreach (var cell in ship.Cells) Occupied.Remove(cell);
    }

    public void Reset()
    {
        Ships = new List<Ship>();
        Occupied = new Dictionary<(int, int), int>();
        ShotsReceived = new HashSet<(int, int)>();
    }

    public bool FullyPlaced => Ships.Count >= FleetSpec.Length;

    public (string Name, int Length)? NextShipToPlace() =>
        FullyPlaced ? null : FleetSpec[Ships.Count];

    public FireResult FireAt(int row, int col)
    {
        var cell = (row, col);
        ShotsReceived.Add(cell);
        if (!Occupied.TryGetValue(cell, out int shipIndex))
            return new FireResult { Cell = cell, Outcome = ShotOutcome.Miss, ShipName = null, Sunk = false };
        var ship = Ships[shipIndex];
        ship.RegisterHit(cell);
        return new FireResult { Cell = cell, Outcome = ShotOutcome.Hit, ShipName = ship.Name, Sunk = ship.IsSunk };
    }

    public bool AllSunk => Ships.Count == FleetSpec.Length && Ships.All(s => s.IsSunk);

    public int ShipsAfloat => Ships.Count(s => !s.IsSunk);
}

/// One player's view of shots they've fired at the opponent's board.
public class TargetGrid
{
    public int Rows;
    public int Cols;
    public Dictionary<(int, int), ShotOutcome> State = new();
    public Dictionary<(int, int), string> ShipHits = new();
    public HashSet<string> SunkShips = new();

    public TargetGrid(int rows, int cols)
    {
        Rows = rows;
        Cols = cols;
    }

    public void Record((int, int) cell, ShotOutcome outcome, string? shipName, bool sunk)
    {
        State[cell] = outcome;
        if (outcome == ShotOutcome.Hit && shipName != null)
        {
            ShipHits[cell] = shipName;
            if (sunk) SunkShips.Add(shipName);
        }
    }

    public bool AlreadyShot((int, int) cell) => State.ContainsKey(cell);

    public int ShotsFired => State.Count;
}
