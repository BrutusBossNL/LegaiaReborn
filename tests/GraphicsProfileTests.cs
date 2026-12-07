using System;
using System.IO;
using LegaiaReborn;

static class GraphicsProfileTests
{
    const string OtherSettings = "# Game settings\r\nvolume = 7\r\nalways_escape = on\r\nhd_textures = on\r\n";

    static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
    }

    public static int CaptureLaunch()
    {
        File.WriteAllLines("launch.txt", new[] {
            Environment.GetEnvironmentVariable("PS2_SCALE"),
            Environment.GetEnvironmentVariable("PS2_TEX_OVERRIDES"),
            Environment.GetEnvironmentVariable("PS2_TEX_OVERRIDE_DIR"),
            Environment.GetEnvironmentVariable("PS2_GS_SHADER"),
            Environment.GetEnvironmentVariable("PS2_BLIT_SHADER"),
            Environment.GetEnvironmentVariable("REBORN_DISABLE_MODELS"),
            String.Join("\n", Environment.GetCommandLineArgs(), 1, Environment.GetCommandLineArgs().Length - 1)
        });
        return 0;
    }

    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "legaiagraphics-" + Guid.NewGuid().ToString("N"));
        string userdata = Path.Combine(root, "userdata");
        Directory.CreateDirectory(userdata);
        try
        {
            string settings = Path.Combine(userdata, "settings.ini");
            File.WriteAllText(settings, OtherSettings + "resolution = 1280x720\r\n");
            File.Copy(typeof(GraphicsProfileTests).Assembly.Location, Path.Combine(root, "Legaia2.exe"));
            string index = Path.Combine(root, "textures.tsv");
            File.WriteAllText(Path.Combine(root, "settings.txt"), "launcher-3\nfixture.iso\nfixture-builder\nPreview\n" + index);
            var store = new LauncherStore(root);
            store.ReadSettings();
            Check(store.Profile == GraphicsProfile.FullHd && store.TextureIndex == index &&
                store.Channel == "Preview" && store.LightingEnabled,
                "Existing settings did not migrate to Full HD.");
            store.Profile = GraphicsProfile.Original;
            store.LightingEnabled = false;
            store.SaveSettings();
            store = new LauncherStore(root);
            store.ReadSettings();
            Check(store.Profile == GraphicsProfile.Original && store.TextureIndex == index && !store.LightingEnabled,
                "Original or the highlight preference was not retained.");
            VerifyLaunch(root, settings, index, store.Profile, "1", "0", "640x480", "4:3", "crisp", "0");

            File.WriteAllText(index, "");
            File.WriteAllText(Path.Combine(root, SceneLighting.Filename), "Synthetic present shader file");
            File.WriteAllText(Path.Combine(root, TerrainDetail.PreviousFilename), "Synthetic previous shader file");
            VerifyLaunch(root, settings, index, GraphicsProfile.FullHd, "4", index, "1920x1080", "16:9", "sharp_edges", "2",
                expectedTerrain: TerrainDetail.PreviousFilename);
            File.WriteAllText(Path.Combine(root, TerrainDetail.Filename), "Synthetic shader file");
            VerifyLaunch(root, settings, index, GraphicsProfile.FullHd, "4", index, "1920x1080", "16:9", "sharp_edges", "2");
            VerifyLaunch(root, settings, index, GraphicsProfile.FullHd, "4", index, "1920x1080", "16:9", "sharp_edges", "2", false);
            VerifyLaunch(root, settings, index, GraphicsProfile.FullHd, "4", index, "1920x1080", "16:9", "sharp_edges", "2", true, false);
            VerifyLaunch(root, settings, index, GraphicsProfile.Original, "1", "0", "640x480", "4:3", "crisp", "0");
            string mod = Path.Combine(root, "character swap.iso");
            File.WriteAllText(mod, "");
            VerifyLaunch(root, settings, index, GraphicsProfile.Original, "1", "0", "640x480", "4:3", "crisp", "0", modDisc: mod);
            Console.WriteLine("PASS graphics profile migration, persistence and child process configuration");
        }
        finally { Directory.Delete(root, true); }
    }

    static void VerifyLaunch(string root, string settings, string index, string profile,
        string scale, string texture, string resolution, string aspect, string filter, string text,
        bool terrainEnabled = true, bool lightingEnabled = true, string expectedTerrain = TerrainDetail.Filename, string modDisc = "")
    {
        using (var child = MysticsLaunch.Start(root, index, profile, terrainEnabled, lightingEnabled, modDisc))
        {
            Check(child.WaitForExit(10000) && child.ExitCode == 0, "The synthetic game failed to start.");
        }
        string[] env = File.ReadAllLines(Path.Combine(root, "launch.txt"));
        string shader = profile == GraphicsProfile.Original || !terrainEnabled ? "" : Path.Combine(root, expectedTerrain);
        string present = profile == GraphicsProfile.Original || !lightingEnabled ? "" : Path.Combine(root, SceneLighting.Filename);
        string modelBypass = profile == GraphicsProfile.Original ? "1" : "";
        Check(env.Length == (modDisc.Length == 0 ? 7 : 8) &&
            (modDisc.Length == 0 ? env[6] == "" : env[6] == "--mod-disc" && env[7] == modDisc),
            "The synthetic game received the wrong disc arguments.");
        Check(env[0] == scale && env[1] == texture && env[2] == "0" && env[3] == shader &&
            env[4] == present && env[5] == modelBypass,
            "The synthetic game received the wrong environment.");
        string ini = File.ReadAllText(settings);
        Check(ini.StartsWith(OtherSettings, StringComparison.Ordinal) &&
            ini.Contains("resolution = " + resolution + "\r\n") && ini.Contains("aspect = " + aspect + "\r\n") &&
            ini.Contains("filter = " + filter + "\r\n") && ini.Contains("text = " + text + "\r\n") &&
            ini == GraphicsProfile.ChangeSettings(ini, profile), "The game received the wrong settings file.");
    }
}
