using System;
using System.IO;
using LegaiaReborn;

static class BuildInstallationTests
{
    static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    static void Reject(Action operation)
    {
        try { operation(); }
        catch (IOException) { return; }
        throw new Exception("Invalid build installation was accepted.");
    }

    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "legaiabuild-" + Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "Mystics source");
        string first = Path.Combine(root, "Build one");
        string second = Path.Combine(root, "Different folder", "Build two");
        string third = Path.Combine(root, "Failed build");
        string discFolder = Path.Combine(source, "disc");
        Directory.CreateDirectory(discFolder);
        try
        {
            string disc = Path.Combine(discFolder, "fixture.ISO");
            File.WriteAllText(disc, "Synthetic disc data");
            Check(BuildInstallation.DiscImage(source) == disc, "The build did not identify its original disc.");
            string extraDisc = Path.Combine(discFolder, "wrong.iso");
            File.WriteAllText(extraDisc, "");
            Reject(() => BuildInstallation.DiscImage(source));
            File.Delete(extraDisc);
            foreach (string file in new[] { "Legaia2.exe", "SDL2.dll", "standalone.ini", "old-save.ps2" })
                File.WriteAllText(Path.Combine(source, file), file);
            string shaderFolder = Path.Combine(source, @"ps2-native-recomp\runtime\src\gs\gpu");
            Directory.CreateDirectory(shaderFolder);
            File.WriteAllText(Path.Combine(shaderFolder, "gs.wgsl"), "// An incompatible shader");

            Directory.CreateDirectory(first);
            BuildInstallation.Install(source, first, disc);
            BuildInstallation.Install(source, second, disc);
            Reject(() => BuildInstallation.Install(source, first, disc));
            Check(!Directory.Exists(Path.Combine(first, "disc")) && !File.Exists(Path.Combine(first, "old-save.ps2")) &&
                !File.Exists(Path.Combine(first, TerrainDetail.Filename)) &&
                File.ReadAllText(Path.Combine(first, "userdata", "settings.ini")) == "disc = " + disc + "\n",
                "The installed build copied unrelated data or lost its disc reference.");
            File.Delete(Path.Combine(source, "SDL2.dll"));
            Reject(() => BuildInstallation.Install(source, third, disc));
            Check(!Directory.Exists(third) && Directory.GetDirectories(root, ".legaiabuild-*").Length == 0,
                "A failed install left a partially installed build.");

            string preferences = Path.Combine(root, "launcher data");
            Directory.CreateDirectory(preferences);
            File.WriteAllText(Path.Combine(preferences, "settings.txt"),
                "launcher-5\n\n\nPreview\n\nfull-hd\n" + first + "\n" + first);
            var store = new LauncherStore(preferences);
            store.ReadSettings();
            Check(store.TerrainEnabled && store.ActiveInstallation == first && store.Installations.Count == 1,
                "Existing build settings did not migrate to the terrain option.");
            store.AddInstallation(second);
            Check(store.ActiveInstallation == first, "Adding a second build changed the active build.");
            store.AddInstallation(second.ToUpperInvariant() + Path.DirectorySeparatorChar);
            Check(store.Installations.Count == 2, "The same directory was registered twice.");
            store.ActiveInstallation = second;
            store.TerrainEnabled = false;
            store.ModDisc = disc;
            store.SaveSettings();
            store = new LauncherStore(preferences);
            store.ReadSettings();
            Check(store.HasBuildLibrary && store.Installations.Count == 2 && store.ActiveInstallation == second && !store.TerrainEnabled,
                "The selected build did not survive launcher restart.");
            Check(store.ModDisc == disc, "The selected modded disc did not survive launcher restart.");
            store.Installations.Clear();
            store.ActiveInstallation = "";
            store.SaveSettings();
            store = new LauncherStore(preferences);
            store.ReadSettings();
            Check(store.HasBuildLibrary && store.Installations.Count == 0 && File.Exists(Path.Combine(second, "Legaia2.exe")),
                "Unlisting a build lost its installed files.");
            Console.WriteLine("PASS separate build installations, failure cleanup and persistent active selection");
        }
        finally { Directory.Delete(root, true); }
    }
}
