using System;

namespace LegaiaReborn
{
    static class TerrainDetail
    {
        public const string Filename = "legaiabuild-materials-v7.wgsl";
        public const string PreviousFilename = "legaiabuild-materials-v6.wgsl";
        public static readonly string[] FallbackFilenames = {
            PreviousFilename, "legaiabuild-materials-v5.wgsl", "legaiabuild-materials-v4.wgsl", "legaiabuild-materials-v3.wgsl",
            "legaiabuild-materials-v2.wgsl", "legaiabuild-terrain-v1.wgsl"
        };
        const string ShaderHash = "903D3D213B71785954EDB95728DF3BCB99BB300A0AA6087A8CB827D9859E6E37";
        const string PlotAnchor = "fn plot(s: Setup,";
        const string TexelAnchor = "        let tr = i32(t & 0xFFu);";
        const string FogAnchor = "    if (has(s, F_FGE)) {";
        const string StartAnchor = "    rt_copy = false;";
        const string TriangleAnchor = "            at = Attr(c.x, c.y, c.z, c.w, t.x, t.y, t.z, t.w, tz);";

        public static string Prepare(string source, string destination)
        {
            string shader = ShaderOverride.ReadPinned(source, "gs.wgsl", ShaderHash);
            if (shader == null) return null;
            shader = shader.Replace(PlotAnchor, ShaderOverride.ReadModule("TerrainDetail.wgsl") + "\n" + PlotAnchor);

            shader = shader.Replace(StartAnchor, StartAnchor + "\n    reborn_terrain_footprint = 2.0;\n    reborn_glyph_edge = false;");
            const string SampleAnchor = "fn sample(s: Setup, uin: f32, vin: f32, k: u32) -> u32 {";
            shader = shader.Replace(SampleAnchor, SampleAnchor + @"
    if (reborn_glyph_edge) {
        return reborn_glyph_sample(s, uin, vin, k);
    }
    if (reborn_terrain_footprint < 0.72 && !rt_copy && !upscaled_source &&
        (s.dec == 0xFFFFFFFFu || ((s.dec >> 28u) & 7u) == 0u) &&
        (!has(s, F_ABE) || (has(s, F_ATE) && mode(s, 12u, 8u) == 68u)) &&
        (s.tpsm == 0x13u || s.tpsm == 0x14u)) {
        return reborn_opaque_sample(s, uin, vin, k);
    }");
            const string SpriteAnchor = "            if (point && abs(du)";
            int sprite = shader.IndexOf(SpriteAnchor, StringComparison.Ordinal);
            shader = shader.Insert(sprite, @"
            reborn_glyph_edge = sharp_sprite && !rt_copy && !upscaled_source && !is_hd_override &&
                has(s, F_TME) && has(s, F_TCC) && has(s, F_ABE) && !mip_levels(s) &&
                (s.tpsm == 0x13u || s.tpsm == 0x14u) && abs(dx) <= 64.0 && abs(dy) <= 40.0 &&
                abs(dx) >= 3.0 && abs(dy) >= 5.0;
");
            shader = shader.Replace("if (point && abs(du)", "if (point && !reborn_glyph_edge && abs(du)");
            shader = shader.Replace("if (point && abs(dv)", "if (point && !reborn_glyph_edge && abs(dv)");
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
    if (any(reborn_gain != vec3<f32>(1.0))) {
        r = clamp255(i32(round(f32(r) * reborn_gain.r)));
        g = clamp255(i32(round(f32(g) * reborn_gain.g)));
        b = clamp255(i32(round(f32(b) * reborn_gain.b)));
    }
");
            shader = shader.Insert(texture, @"
        if (reborn_terrain_footprint < 1.15) {
            let blended = has(s, F_ABE);
            let cutout = blended && has(s, F_ATE) && (t >> 24u) >= 96u;
            let vertex_light = vec3<f32>(at.r, at.g, at.b);
            // The opening lake uses a fogged, framebuffer-only additive overlay.
            let water_overlay = blended && has(s, F_FGE) && has(s, F_ATE) && !has(s, F_FST) &&
                mode(s, 0u, 3u) == 0u && mode(s, 4u, 2u) == 1u &&
                mode(s, 12u, 8u) == 72u && s.tw == 6u && s.th == 6u &&
                at.a > 0.0 && at.a < 64.0;
            if (water_overlay) {
                reborn_gain = reborn_water_gain(vec2<f32>(u, v), t, vertex_light);
            } else if (!blended || cutout) {
                reborn_gain = reborn_surface_gain(t, vec2<f32>(u, v), vertex_light, cutout);
            }
        }
");
            shader = shader.Insert(color, "    var reborn_gain = vec3<f32>(1.0);\n");

            return ShaderOverride.Write(destination, Filename, shader);
        }
    }
}
