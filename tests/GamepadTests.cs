using System;
using LegaiaReborn;

static class GamepadTests
{
    public static void Run(string runtimeDirectory)
    {
        Expect(Direction.None, GamepadInput.ResolveDirection(false, false, false, false, 13999, 500));
        Expect(Direction.Up, GamepadInput.ResolveDirection(true, false, false, false, 32767, 0));
        Expect(Direction.Down, GamepadInput.ResolveDirection(false, false, false, false, 20000, 30000));
        Expect(Direction.Left, GamepadInput.ResolveDirection(false, false, false, false, -32768, 0));
        Expect(Direction.Right, GamepadInput.ResolveDirection(false, false, false, true, 0, 0));
        Console.WriteLine("PASS controller direction mapping and dead zone");
        if (runtimeDirectory == null) return;
        using (var input = new GamepadInput(runtimeDirectory, useLocalMappings: false))
        {
            if (!input.Ready || input.CommunityMappings <= 0 || input.MappingError != null)
                throw new Exception(input.Status + " " + input.MappingError);
            bool restart;
            input.Poll(out restart);
            Console.WriteLine("PASS SDL3 initialization, mapping database and polling (" + input.CommunityMappings + " mappings added)");
        }
    }

    static void Expect(Direction expected, Direction actual)
    {
        if (expected != actual) throw new Exception("Expected " + expected + ", got " + actual);
    }
}
