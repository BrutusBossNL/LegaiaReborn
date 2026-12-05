"""Reusable folded grass mesh primitives and their original materials."""

import math


def append_blade(vertices, faces, position, rng, scale):
    x, y, z = position
    angle = rng.uniform(0, math.tau)
    dx, dy = math.cos(angle), math.sin(angle)
    height = scale * rng.uniform(0.092, 0.38)
    lean = height * rng.uniform(0.17, 0.91)
    width = scale * rng.uniform(0.011, 0.037)
    start = len(vertices)
    for t in (0.0, 0.29, 0.60, 0.83, 1.0):
        qx, qy = x + dx * lean * t * t, y + dy * lean * t * t
        qz = z + height * (t - t * t * 0.09)
        w = width * max(0.045, (1.0 - t) ** 0.8) * 0.5
        vertices.extend(((qx - dy * w, qy + dx * w, qz), (qx, qy, qz + w * 0.38),
                         (qx + dy * w, qy - dx * w, qz)))
    for row in range(4):
        k = start + row * 3
        faces.extend(((k, k + 1, k + 4, k + 3), (k + 1, k + 2, k + 5, k + 4)))


def blade_materials(create_material):
    palette = ((0.10, 0.17, 0.038), (0.18, 0.28, 0.073),
               (0.28, 0.34, 0.093), (0.42, 0.38, 0.135))
    return [create_material("Grass blade %d" % i, color, 0.82) for i, color in enumerate(palette)]
