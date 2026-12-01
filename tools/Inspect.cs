using System;
using LegaiaReborn;

static class InspectCommand
{
    static int Main(string[] args)
    {
        bool export = args.Length == 3 && args[0] == "--export-boot";
        if (args.Length != 1 && !export)
        {
            Console.Error.WriteLine("Usage: LegaiaInspect.exe <path-to-iso>");
            Console.Error.WriteLine("       LegaiaInspect.exe --export-boot <path-to-iso> <new-output-directory>");
            return 2;
        }
        try
        {
            if (export)
            {
                DiscInspector.ExportBootElf(args[1], args[2]);
                Console.WriteLine("Exported boot.elf and input.json to " + args[2]);
            }
            else Console.WriteLine(DiscInspector.Inspect(args[0]));
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }
}
