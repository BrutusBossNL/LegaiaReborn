// Original procedural surface detail for textured 3D triangles.
// The game still supplies the triangle, texture, vertex light and fog.
var<private> reborn_terrain_footprint: f32;
var<private> reborn_glyph_edge: bool;

fn reborn_hash(id: vec2<f32>) -> f32 {
    let p = fract(vec3<f32>(id.x, id.y, id.x) * vec3<f32>(0.1031, 0.11369, 0.13787));
    let q = p + dot(p, p.yzx + vec3<f32>(19.19));
    return fract((q.x + q.y) * q.z);
}

fn reborn_earth(uv: vec2<f32>) -> f32 {
    let p = uv * 0.78;
    let id = floor(p);
    let f = fract(p);
    let w = f * f * (vec2<f32>(3.0) - 2.0 * f);
    let top = mix(reborn_hash(id), reborn_hash(id + vec2<f32>(1.0, 0.0)), w.x);
    let bottom = mix(reborn_hash(id + vec2<f32>(0.0, 1.0)), reborn_hash(id + vec2<f32>(1.0, 1.0)), w.x);
    return mix(top, bottom, w.y);
}

fn reborn_tuft(p: vec2<f32>) -> f32 {
    let id = floor(p);
    let seed = reborn_hash(id);
    let shape = reborn_hash(id + vec2<f32>(17.0, 29.0));
    let f = fract(p) - vec2<f32>(0.32 + seed * 0.36, 0.3 + shape * 0.4);
    let lean = mix(-2.2, 2.2, shape);
    let lengthwise = (f.y + lean * f.x) * inverseSqrt(1.0 + lean * lean);
    let across = (f.x - lean * f.y) * inverseSqrt(1.0 + lean * lean) - 0.45 * lengthwise * lengthwise;
    let tip = clamp(abs(lengthwise) / mix(0.12, 0.36, seed), 0.0, 1.0);
    let width = mix(0.095, 0.018, tip);
    let blade = (1.0 - smoothstep(0.0, width, abs(across))) * (1.0 - smoothstep(0.52, 1.0, tip));
    let boundary = smoothstep(0.02, 0.16, min(min(fract(p.x), 1.0 - fract(p.x)), min(fract(p.y), 1.0 - fract(p.y))));
    return blade * boundary * mix(0.38, 1.0, seed);
}

fn reborn_grass(uv: vec2<f32>) -> f32 {
    let p = uv * 0.59;
    let distortion = vec2<f32>(reborn_earth(uv * 0.29), reborn_earth(uv * 0.33 + vec2<f32>(13.0, 23.0)));
    let warped = p + distortion * 1.4;
    let cross_layer = vec2<f32>(warped.x * 0.71 - warped.y * 0.70, warped.x * 0.70 + warped.y * 0.71);
    return max(reborn_tuft(warped), 0.72 * reborn_tuft(cross_layer * 1.46 + vec2<f32>(5.7, 9.2)));
}

fn reborn_stone(uv: vec2<f32>) -> f32 {
    let layers = reborn_earth(uv * 0.63);
    let pores = reborn_earth(uv * 1.65 + vec2<f32>(17.0, 7.0));
    return mix(layers, pores, 0.29);
}

fn reborn_wood(uv: vec2<f32>) -> f32 {
    let bend = reborn_earth(uv * vec2<f32>(0.18, 0.06));
    let grain = reborn_earth(vec2<f32>(uv.x * 0.96 + bend * 1.8, uv.y * 0.15));
    let pores = reborn_earth(uv * vec2<f32>(1.47, 0.63) + vec2<f32>(17.0, 9.0));
    return mix(grain, pores, 0.23);
}

fn reborn_leaf(uv: vec2<f32>) -> f32 {
    let warp = vec2<f32>(reborn_earth(uv * 0.31), reborn_earth(uv * 0.27 + vec2<f32>(7.0, 17.0)));
    let p = uv * vec2<f32>(0.64, 0.52) + warp * 1.65;
    let row = floor(p.y);
    let x = p.x + fract(row * 0.57);
    let seed = reborn_hash(vec2<f32>(floor(x), row));
    let pos = fract(vec2<f32>(x, p.y)) - vec2<f32>(0.37 + 0.26 * seed, 0.5);
    let arc = pos.x + (seed - 0.5) * pos.y * 2.1;
    let ribs = 0.5 + 0.5 * cos((abs(arc) * 2.4 + pos.y * 1.9) * 10.0);
    let leaf = 1.0 - smoothstep(0.13, 0.35 + seed * 0.13, length(vec2<f32>(arc * 1.4, pos.y)));
    return mix(warp.x * 0.7, leaf * (0.32 + 0.40 * ribs + 0.24 * seed), 0.56);
}

fn reborn_water_gain(uv: vec2<f32>, texel: u32, light: vec3<f32>) -> vec3<f32> {
    let c = unpack4(texel).rgb / 255.0;
    let lit = c * clamp(light / 128.0, vec3<f32>(0.0), vec3<f32>(1.4));
    let cool = max(c.b - c.r, (light.b - light.r) / 128.0);
    let liquid = smoothstep(-0.02, 0.07, cool) * smoothstep(0.052, 0.25, max(lit.b, lit.g));
    if (liquid <= 0.0) {
        return vec3<f32>(1.0);
    }
    let phase = reborn_earth(uv * 0.19) * 4.2;
    let wave = sin(uv.x * 0.57 + uv.y * 1.62 + phase);
    let intersecting = sin(-uv.x * 1.08 + uv.y * 1.09 - phase);
    let glint = smoothstep(0.53, 0.95, wave * 0.58 + intersecting * 0.42);
    let fade = 1.0 - smoothstep(0.26, 0.82, reborn_terrain_footprint);
    return vec3<f32>(1.0) + liquid * fade * (-vec3<f32>(0.075, 0.047, 0.024) +
        glint * vec3<f32>(0.13, 0.38, 0.52));
}

fn reborn_fiber(uv: vec2<f32>) -> f32 {
    let skew = vec2<f32>(uv.x + uv.y * 0.28, uv.y - uv.x * 0.28);
    let threads = abs(fract(skew * vec2<f32>(0.54, 0.41)) * 2.0 - vec2<f32>(1.0));
    let over = fract(dot(floor(skew * vec2<f32>(0.54, 0.41)), vec2<f32>(0.5))) < 0.25;
    return mix(threads.x, threads.y, select(0.35, 0.65, over)) * 0.63 + reborn_earth(uv * 0.55) * 0.37;
}

fn reborn_surface_gain(texel: u32, uv: vec2<f32>, vertex_light: vec3<f32>, cutout: bool) -> vec3<f32> {
    let c = unpack4(texel).rgb / 255.0;
    // Include warm shadows, pastel highlights, and reddish skin. Grade out the
    // effect at the color boundaries to avoid seams across the same material.
    let red = c.r - c.g;
    let warmth = c.r - c.b;
    let complexion = smoothstep(-0.027, 0.006, red) *
        smoothstep(-0.005, 0.028, warmth) *
        (1.0 - smoothstep(0.27, 0.39, red)) *
        (1.0 - smoothstep(0.30, 0.48, c.g - c.b));
    if (complexion >= 0.999) {
        return vec3<f32>(1.0);
    }

    let green = smoothstep(-0.02, 0.035, c.g - c.r) * smoothstep(0.018, 0.075, c.g - c.b);
    let earth = smoothstep(0.015, 0.07, c.r - c.g) *
                smoothstep(0.024, 0.14, c.g - c.b) *
                (1.0 - smoothstep(0.17, 0.34, c.r - c.g));
    let hi = max(c.r, max(c.g, c.b));
    let range = hi - min(c.r, min(c.g, c.b));
    let stone = 0.65 * (1.0 - smoothstep(0.055, 0.21, range)) * (1.0 - smoothstep(0.63, 0.86, hi));
    let wood = 0.95 * smoothstep(0.0, 0.025, c.r - c.b) *
                (1.0 - smoothstep(0.08, 0.16, range)) * (1.0 - smoothstep(0.47, 0.70, hi));
    let fiber = 0.55 * smoothstep(0.09, 0.24, c.b - c.r) * smoothstep(0.06, 0.17, range) *
                (1.0 - smoothstep(0.55, 0.82, hi));
    let solid = max(wood, max(stone, fiber));
    let detail = max(max(green, earth), solid) * smoothstep(0.055, 0.22, hi) * (1.0 - complexion);
    if (detail <= 0.0) {
        return vec3<f32>(1.0);
    }

    // Two samples along a fixed, shallow material-space light direction approximate a normal from height.
    // The existing per-vertex lighting controls the strength and still modulates the result in plot().
    let offset = vec2<f32>(0.38, -0.29);
    var relief: f32;
    var height: f32;
    let grassy = green >= max(earth, solid);
    if (grassy) {
        if (cutout) {
            height = reborn_leaf(uv);
            relief = height - reborn_leaf(uv + offset);
        } else {
            height = reborn_grass(uv);
            relief = height - reborn_grass(uv + offset);
        }
    } else if (earth >= solid) {
        height = reborn_earth(uv);
        relief = height - reborn_earth(uv + offset);
    } else if (wood >= max(stone, fiber)) {
        height = reborn_wood(uv);
        relief = height - reborn_wood(uv + vec2<f32>(0.42, -0.12));
    } else if (stone >= fiber) {
        height = reborn_stone(uv);
        relief = height - reborn_stone(uv + offset);
    } else {
        height = reborn_fiber(uv);
        relief = height - reborn_fiber(uv + offset);
    }
    let light = clamp(dot(vertex_light, vec3<f32>(0.213, 0.715, 0.072)) / 128.0, 0.0, 1.0);
    let fade = 1.0 - smoothstep(0.38, 1.15, reborn_terrain_footprint);
    var shade = vec3<f32>(0.36 * relief * light + (height - 0.35) * mix(0.12, 0.30, green));
    if (grassy) {
        let soil_mix = reborn_earth(uv * 0.13 + vec2<f32>(9.0, 4.0));
        let dry = smoothstep(0.53, 0.83, soil_mix);
        shade += mix(vec3<f32>(-0.09, 0.08, -0.03), vec3<f32>(0.22, -0.07, 0.03), dry) * 0.67;
    }
    return vec3<f32>(1.0) + clamp(shade * detail * fade, vec3<f32>(-0.23), vec3<f32>(0.25));
}

// Smooth magnified opaque indexed art while retaining strong dyed and painted edges.
fn reborn_opaque_sample(s: Setup, uin: f32, vin: f32, k: u32) -> u32 {
    let p = vec2<f32>(uin, vin) - vec2<f32>(0.5);
    let ij = vec2<i32>(floor(p));
    let f = fract(p);
    let a = fetch(s, ij.x, ij.y, k);
    let b = fetch(s, ij.x + 1, ij.y, k);
    let c = fetch(s, ij.x, ij.y + 1, k);
    let d = fetch(s, ij.x + 1, ij.y + 1, k);
    let base = select(select(a, b, f.x >= 0.5), select(c, d, f.x >= 0.5), f.y >= 0.5);
    let smooth_texel = blend4(a, b, c, d, f.x, f.y);
    let variable_alpha = (((a ^ b) | (a ^ c) | (a ^ d)) & 0xFF000000u) != 0u;
    if ((has(s, F_TCC) && variable_alpha) || (has(s, F_ABE) && (base >> 24u) < 120u)) {
        return select(base, smooth_texel, has(s, F_BILINEAR));
    }
    let reference = unpack4(base);
    let smooth_color = unpack4(smooth_texel);
    let range = abs(smooth_color.rgb - reference.rgb);
    let edge = smoothstep(13.0, 46.0, max(range.r, max(range.g, range.b)));
    let magnification = 1.0 - smoothstep(0.36, 0.72, reborn_terrain_footprint);
    let fraction = mix(f, f * f * (vec2<f32>(3.0) - 2.0 * f), magnification);
    let filtered = unpack4(blend4(a, b, c, d, fraction.x, fraction.y)).rgb;
    let rgb = vec3<u32>(round(select(
        mix(reference.rgb, smooth_color.rgb, (1.0 - edge * 0.82) * magnification),
        filtered, has(s, F_BILINEAR))));
    return rgb.r | (rgb.g << 8u) | (rgb.b << 16u) | (base & 0xFF000000u);
}

// Interpolate sprite coverage with premultiplied color so adjacent transparent
// atlas texels cannot darken the anti-aliased edge of a glyph.
fn reborn_glyph_sample(s: Setup, uin: f32, vin: f32, k: u32) -> u32 {
    let p = vec2<f32>(uin, vin) - vec2<f32>(0.5);
    let ij = vec2<i32>(floor(p));
    let f = fract(p);
    let c00 = fetch(s, ij.x, ij.y, k);
    let c10 = fetch(s, ij.x + 1, ij.y, k);
    let c01 = fetch(s, ij.x, ij.y + 1, k);
    let c11 = fetch(s, ij.x + 1, ij.y + 1, k);
    let a = unpack4(c00);
    let b = unpack4(c10);
    let c = unpack4(c01);
    let d = unpack4(c11);
    let low = min(min(a.a, b.a), min(c.a, d.a));
    let high = max(max(a.a, b.a), max(c.a, d.a));
    if (high - low < 24.0 || low > 8.0) {
        if (has(s, F_BILINEAR)) {
            return blend4(c00, c10, c01, c11,
                select(f.x, sharpen(f.x), sharp_sprite), select(f.y, sharpen(f.y), sharp_sprite));
        }
        return fetch(s, i32(floor(uin)), i32(floor(vin)), k);
    }
    let w = vec4<f32>((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y);
    let aw = w * vec4<f32>(a.a, b.a, c.a, d.a);
    let coverage = dot(aw, vec4<f32>(1.0));
    let rgb = (aw.x * a.rgb + aw.y * b.rgb + aw.z * c.rgb + aw.w * d.rgb) / max(coverage, 0.0001);
    let bytes = vec4<u32>(clamp(round(vec4<f32>(rgb, coverage)), vec4<f32>(0.0), vec4<f32>(255.0)));
    return bytes.r | (bytes.g << 8u) | (bytes.b << 16u) | (bytes.a << 24u);
}
