// Colored highlight spill in the presentation pass, before the runtime overlay.
// The source buffer is already composited, so this is deliberately not a light or shadow query.
fn reborn_emission(c: vec3<f32>) -> vec3<f32> {
    let peak = max(c.r, max(c.g, c.b));
    let chroma = peak - min(c.r, min(c.g, c.b));
    let energy = smoothstep(0.69, 0.99, peak) * smoothstep(0.25, 0.61, chroma);
    return c * c * energy;
}

fn reborn_highlight(uv: vec2<f32>, size: vec2<f32>) -> vec3<f32> {
    let p = vec2<i32>(uv * size);
    return reborn_emission(texel(blit.current, p.x, p.y).rgb);
}

fn reborn_highlight_spill(color: vec3<f32>, uv: vec2<f32>) -> vec3<f32> {
    let size = vec2<f32>(f32(blit.width), f32(blit.height));
    let aspect = f32(blit.out_height) / max(f32(blit.out_width), 1.0);
    let h = vec2<f32>(0.0055 * aspect, 0.0);
    let v = vec2<f32>(0.0, 0.0055);
    let inner = reborn_highlight(uv + h, size) + reborn_highlight(uv - h, size) +
                reborn_highlight(uv + v, size) + reborn_highlight(uv - v, size);
    let a = (h + v) * 1.65;
    let b = (h - v) * 1.65;
    let outer = reborn_highlight(uv + a, size) + reborn_highlight(uv - a, size) +
                reborn_highlight(uv + b, size) + reborn_highlight(uv - b, size);
    let spill = inner * 0.048 + outer * 0.025;
    if (all(spill == vec3<f32>(0.0))) {
        return color;
    }
    let base = clamp(color, vec3<f32>(0.0), vec3<f32>(1.0));
    return min(base + vec3<f32>(0.09), sqrt(base * base + spill * (vec3<f32>(1.0) - base) * 0.40));
}
