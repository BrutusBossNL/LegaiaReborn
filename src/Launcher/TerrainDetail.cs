using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LegaiaReborn
{
    static class TerrainDetail
    {
        public const string Filename = "legaiabuild-terrain-v1.wgsl";
        const string ShaderHash = "903D3D213B71785954EDB95728DF3BCB99BB300A0AA6087A8CB827D9859E6E37";
        const string PlotAnchor = "fn plot(s: Setup,";
        const string TexelAnchor = "        let tr = i32(t & 0xFFu);";
        const string FogAnchor = "    if (has(s, F_FGE)) {";
        const string StartAnchor = "    rt_copy = false;";
        const string TriangleAnchor = "            at = Attr(c.x, c.y, c.z, c.w, t.x, t.y, t.z, t.w, tz);";

        public static string Prepare(string source, string destination)
        {
            string path = Path.Combine(source, @"ps2-native-recomp\runtime\src\gs\gpu\gs.wgsl");
            if (!File.Exists(path) || new FileInfo(path).Length > 120000) return null;
            string shader = File.ReadAllText(path).Replace("\r\n", "\n");
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(shader))).Replace("-", "") != ShaderHash)
                    return null;

            var assembly = typeof(TerrainDetail).Assembly;
            using (var stream = assembly.GetManifestResourceStream("LegaiaReborn.TerrainDetail.wgsl"))
            using (var reader = new StreamReader(stream))
                shader = shader.Replace(PlotAnchor, reader.ReadToEnd().Replace("\r\n", "\n") + "\n" + PlotAnchor);

            shader = shader.Replace(StartAnchor, StartAnchor + "\n    reborn_terrain_footprint = 2.0;");
            shader = shader.Replace(TriangleAnchor, TriangleAnchor + @"
            if (SCALE > 1u && !level && !upscaled_source && has(s, F_TME) &&
                has(s, F_ZTE) && s.tw >= 4u && s.th >= 4u) {
                let d1 = t1.xyz - t0.xyz;
                let d2 = t2.xyz - t0.xyz;
                let dx = ((y2 - y0) * d1 + (y0 - y1) * d2) * inv;
                let dy = ((x0 - x2) * d1 + (x1 - x0) * d2) * inv;
                var gradients = max(abs(dx.xy), abs(dy.xy)) / (16.0 * f32(SCALE));
                if (!has(s, F_FST)) {
                    if (abs(t.z) > 0.000001) {
                        let st = t.xy / t.z;
                        let texels = vec2<f32>(f32(1u << s.tw), f32(1u << s.th));
                        gradients = max(abs(dx.xy - st * dx.z), abs(dy.xy - st * dy.z)) *
                            texels / (abs(t.z) * f32(SCALE));
                    } else {
                        gradients = vec2<f32>(2.0);
                    }
                }
                reborn_terrain_footprint = max(gradients.x, gradients.y);
            }");
            int plot = shader.IndexOf(PlotAnchor, StringComparison.Ordinal);
            int texture = shader.IndexOf(TexelAnchor, plot, StringComparison.Ordinal);
            int color = shader.IndexOf("    if (has(s, F_TME)) {", plot, StringComparison.Ordinal);
            int fog = shader.IndexOf(FogAnchor, texture, StringComparison.Ordinal);
            shader = shader.Insert(fog, @"
    if (reborn_gain != 1.0) {
        r = clamp255(i32(round(f32(r) * reborn_gain)));
        g = clamp255(i32(round(f32(g) * reborn_gain)));
        b = clamp255(i32(round(f32(b) * reborn_gain)));
    }
");
            shader = shader.Insert(texture, @"
        let visible_surface = !has(s, F_ABE) || (has(s, F_ATE) && (t >> 24u) >= 96u);
        if (visible_surface && reborn_terrain_footprint < 1.15) {
            reborn_gain = reborn_surface_gain(t, vec2<f32>(u, v), vec3<f32>(at.r, at.g, at.b));
        }
");
            shader = shader.Insert(color, "    var reborn_gain = 1.0;\n");

            string output = Path.Combine(destination, Filename);
            if (File.Exists(output) && File.ReadAllText(output) == shader) return output;
            string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, shader, new UTF8Encoding(false));
                if (File.Exists(output)) File.Replace(temporary, output, null);
                else File.Move(temporary, output);
            }
            finally { File.Delete(temporary); }
            return output;
        }
    }
}
