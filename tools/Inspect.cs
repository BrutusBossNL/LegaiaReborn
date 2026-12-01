using System;
using LegaiaReborn;

static class InspectCommand
{
    static int Main(string[] args)
    {
        if (args.Length != 1) { Console.Error.WriteLine("Usage: LegaiaInspect.exe <path-to-iso>"); return 2; }
        try { Console.WriteLine(DiscInspector.Inspect(args[0])); return 0; }
        catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }
}
