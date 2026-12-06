namespace LegaiaReborn
{
    static class SceneLighting
    {
        public const string Filename = "legaiabuild-scene-light-v3.wgsl";
        public static readonly string[] FallbackFilenames = {
            "legaiabuild-highlight-sky-v2.wgsl", "legaiabuild-highlight-v1.wgsl"
        };
        const string ShaderHash = "78239B17EC262CB1482714D57FC498E15254B4B5945BC16820C85859C9AF6E2E";

        public static string Prepare(string source, string destination)
        {
            string shader = ShaderOverride.ReadPinned(source, "blit.wgsl", ShaderHash);
            if (shader == null) return null;
            shader = shader.Replace("@fragment\nfn fs(", ShaderOverride.ReadModule("SceneLighting.wgsl") + "\n@fragment\nfn fs(");
            shader = shader.Replace("    return vec4<f32>(clamp(c,",
                "    c = reborn_local_contrast(c, in.uv);\n    c = reborn_sky_tone(reborn_highlight_spill(c, in.uv), in.uv);\n    return vec4<f32>(clamp(c,");
            return ShaderOverride.Write(destination, Filename, shader);
        }
    }
}
