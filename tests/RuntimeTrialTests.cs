using System;
using System.IO;
using LegaiaReborn;

static class RuntimeTrialTests
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Walk(RuntimeTrial trial, string path)
    {
        foreach (char step in path)
        {
            Direction direction;
            switch (step)
            {
                case 'U': direction = Direction.Up; break;
                case 'D': direction = Direction.Down; break;
                case 'L': direction = Direction.Left; break;
                case 'R': direction = Direction.Right; break;
                default: throw new ArgumentException("Invalid route");
            }
            Check(trial.Move(direction), "Route blocked at " + trial.X + "," + trial.Y + " moving " + direction);
        }
    }

    public static void Run()
    {
        var trial = new RuntimeTrial();
        Check(!trial.Move(Direction.Up) && trial.X == 1 && trial.Y == 1, "Wall collision failed.");
        const string firstTwoCells = "DDRRDDLLRRRRRRDDRRRRUULLUU";
        Walk(trial, firstTwoCells + "RRRRU");
        Check(trial.Remaining == 1 && trial.TileAt(9, 3) == '.', "Cell tracking failed.");
        Check(!trial.Move(Direction.Up) && !trial.Complete, "Gate opened early.");
        var restored = new RuntimeTrial();
        restored.Load(trial.Save());
        Check(restored.X == trial.X && restored.Y == trial.Y && restored.Remaining == 1, "Save did not restore position and cells.");
        try { restored.Load("trial-1,13,1,1"); throw new Exception("Invalid gate save accepted."); }
        catch (InvalidDataException) { }
        Check(restored.Save() == trial.Save(), "An invalid save changed the current session.");
        Walk(restored, "DDDDDUUUUUU");
        Check(restored.Complete, "Restored trial was not playable.");
        Walk(trial, "DDDDDUUUUUU");
        Check(trial.Complete && trial.Remaining == 0, "Win condition failed.");
        Check(!trial.Move(Direction.Down), "Movement continued after winning.");
        trial.Reset();
        Check(!trial.Complete && trial.X == 1 && trial.Y == 1 && trial.Remaining == 3 &&
            trial.TileAt(1, 5) == '*' && trial.TileAt(9, 3) == '*' && trial.TileAt(13, 7) == '*',
            "Reset did not restore the full trial.");
        Console.WriteLine("PASS runtime trial walls, cells, locked gate, completion and reset");
    }
}
