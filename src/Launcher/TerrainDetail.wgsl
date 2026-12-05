// Original procedural surface detail for textured 3D triangles.
// The game still supplies the triangle, texture, vertex light and fog.
var<private> reborn_terrain_footprint: f32;

fn reborn_hash(id: vec2<f32>) -> f32 {
    let p = fract(vec3<f32>(id.x, id.y, id.x) * vec3<f32>(0.1031, 0.11369, 0.13787));
    let q = p + dot(p, p.yzx + vec3<f32>(19.19));
    return fract((q.x + q.y) * q.z);
}

fn reborn_grass(uv: vec2<f32>) -> f32 {
    let p = uv * vec2<f32>(0.64, 0.32);
    let id = floor(p);
    let f = fract(p);
    let noise = reborn_hash(id);
    let start = 0.04 + 0.23 * reborn_hash(id + vec2<f32>(17.0, 29.0));
    let blade_length = 0.49 + 0.22 * noise;
    let t = clamp((f.y - start) / blade_length, 0.0, 1.0);
    let taper = mix(0.33, 0.075, t);
    let bend = (noise - 0.5) * (0.48 + 0.25 * t * t);
    let blade = clamp(1.0 - abs(f.x - 0.5 - bend) / taper, 0.0, 1.0);
    let ends = smoothstep(0.0, 0.35, t) * (1.0 - smoothstep(0.72, 1.0, t));
    return blade * ends * mix(0.55, 1.0, noise);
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

fn reborn_stone(uv: vec2<f32>) -> f32 {
    let layers = reborn_earth(uv * 0.63);
    let pores = reborn_earth(uv * 1.65 + vec2<f32>(17.0, 7.0));
    return mix(layers, pores, 0.29);
}

fn reborn_fiber(uv: vec2<f32>) -> f32 {
    let skew = vec2<f32>(uv.x + uv.y * 0.28, uv.y - uv.x * 0.28);
    let threads = abs(fract(skew * vec2<f32>(0.54, 0.41)) * 2.0 - vec2<f32>(1.0));
    let over = fract(dot(floor(skew * vec2<f32>(0.54, 0.41)), vec2<f32>(0.5))) < 0.25;
    return mix(threads.x, threads.y, select(0.35, 0.65, over)) * 0.63 + reborn_earth(uv * 0.55) * 0.37;
}

fn reborn_surface_gain(texel: u32, uv: vec2<f32>, vertex_light: vec3<f32>) -> f32 {
    let c = unpack4(texel).rgb / 255.0;
    let green = smoothstep(-0.02, 0.035, c.g - c.r) * smoothstep(0.018, 0.075, c.g - c.b);
    let earth = smoothstep(0.015, 0.07, c.r - c.g) *
                smoothstep(0.024, 0.14, c.g - c.b) *
                (1.0 - smoothstep(0.17, 0.34, c.r - c.g));
    let hi = max(c.r, max(c.g, c.b));
    let range = hi - min(c.r, min(c.g, c.b));
    let stone = 0.65 * (1.0 - smoothstep(0.055, 0.21, range)) * (1.0 - smoothstep(0.63, 0.86, hi));
    let fiber = 0.55 * smoothstep(0.09, 0.24, abs(c.b - c.r)) * smoothstep(0.06, 0.17, range) *
                (1.0 - smoothstep(0.55, 0.82, hi));
    let detail = max(max(green, earth), max(stone, fiber)) * smoothstep(0.055, 0.22, hi);
    if (detail <= 0.0) {
        return 1.0;
    }

    // Two samples along a fixed, shallow material-space light direction approximate a normal from height.
    // The existing per-vertex lighting controls the strength and still modulates the result in plot().
    let offset = vec2<f32>(0.38, -0.29);
    var relief: f32;
    var height: f32;
    if (green >= max(earth, max(stone, fiber))) {
        height = reborn_grass(uv);
        relief = height - reborn_grass(uv + offset);
    } else if (earth >= max(stone, fiber)) {
        height = reborn_earth(uv);
        relief = height - reborn_earth(uv + offset);
    } else if (stone >= fiber) {
        height = reborn_stone(uv);
        relief = height - reborn_stone(uv + offset);
    } else {
        height = reborn_fiber(uv);
        relief = height - reborn_fiber(uv + offset);
    }
    let light = clamp(dot(vertex_light, vec3<f32>(0.213, 0.715, 0.072)) / 128.0, 0.0, 1.0);
    let fade = 1.0 - smoothstep(0.38, 1.15, reborn_terrain_footprint);
    let shade = (0.50 * relief * light + (height - 0.45) * mix(0.12, 0.24, green));
    return 1.0 + clamp(shade * detail * fade, -0.22, 0.22);
}
