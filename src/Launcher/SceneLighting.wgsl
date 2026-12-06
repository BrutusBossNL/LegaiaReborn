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

// Reinforce lighting already painted into the scene using two screen-space
// neighborhoods. The present pass has color samples but no scene depth.
fn reborn_local_contrast(color: vec3<f32>, uv: vec2<f32>) -> vec3<f32> {
    let perceptual = vec3<f32>(0.213, 0.715, 0.072);
    let center = dot(color, perceptual);
    if (center < 0.055 || center > 0.87) {
        return color;
    }
    let size = vec2<f32>(f32(blit.width), f32(blit.height));
    let p = vec2<i32>(uv * size);
    let step = clamp(i32(size.y * 0.005), 2, 10);
    let sides = 0.5 * (texel(blit.current, p.x - step, p.y).rgb +
                       texel(blit.current, p.x + step, p.y).rgb);
    let overhead = texel(blit.current, p.x, p.y - step * 2).rgb;
    let below = texel(blit.current, p.x, p.y + step * 2).rgb;
    let lit_above = dot(overhead, perceptual);
    let lit_below = dot(below, perceptual);
    let average = dot(sides * 0.5 + (overhead + below) * 0.25, perceptual);
    let difference = center - average;
    // Large discontinuities are often silhouettes, text or effects.
    let edge = 1.0 - smoothstep(0.10, 0.24, abs(difference));
    let crease = smoothstep(0.014, 0.13, lit_above - lit_below) * smoothstep(0.024, 0.18, average);
    let relight = clamp(0.43 * difference - crease * 0.024, -0.045, 0.035) * edge;
    return max(vec3<f32>(0.0), color * (1.0 + relight / max(center, 0.18)));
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

fn reborn_bluebias(c: vec3<f32>) -> f32 {
    return smoothstep(0.095, 0.21, c.b - c.r) * smoothstep(0.024, 0.09, c.b - c.g) *
           smoothstep(0.29, 0.57, c.b);
}

fn reborn_sky_tone(color: vec3<f32>, uv: vec2<f32>) -> vec3<f32> {
    let top = 1.0 - smoothstep(0.22, 0.52, uv.y);
    let center = reborn_bluebias(color);
    if (top * center <= 0.0) {
        return color;
    }
    let size = vec2<f32>(f32(blit.width), f32(blit.height));
    let p = vec2<i32>(uv * size);
    let dist = max(vec2<i32>(size * 0.008), vec2<i32>(1));
    let left = reborn_bluebias(texel(blit.current, p.x - dist.x, p.y).rgb);
    let right = reborn_bluebias(texel(blit.current, p.x + dist.x, p.y).rgb);
    let above = reborn_bluebias(texel(blit.current, p.x, p.y - dist.y).rgb);
    let below = reborn_bluebias(texel(blit.current, p.x, p.y + dist.y).rgb);
    let wide = min(min(left, right), min(above, below));
    let shift = mix(vec3<f32>(-0.032, 0.004, 0.047), vec3<f32>(0.038, 0.057, 0.051), uv.y * 2.0);
    return color + shift * wide * center * top;
}
