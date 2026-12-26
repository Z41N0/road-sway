"""Makes the 3D models beside the road, in the same cartoon style as the cars: round leafy
trees, bushes, chunky rocks, grass tufts, the concrete barrier and the streetlight.

Usage:  python Tools/make_roadside.py
Needs only Python (it uses the model builder from make_cars.py, in the same folder).

Writes .obj files into Car Game/Assets/RoadSway/Resources/Roadside. The trees also get a
simple "_Far" version for the distance. Sizes are in metres; every model stands on y = 0.
The parts use these material names, which the game replaces with its own materials
(HighwayWorld.cs, RoadsideMaterial): Leaf, LeafLight, Bark, Stone, Concrete, Steel, Lamp.
"""
import math
import os
import random

from make_cars import Mesh, RESOURCES, write_material_list

FOLDER = os.path.join(RESOURCES, "Roadside")
MATERIALS = ["Leaf", "LeafLight", "Bark", "Stone", "Concrete", "Steel", "Lamp"]
# Placeholder colours (how the models look in a 3D viewer; the game uses its own materials).
COLOURS = {
    "Leaf": "0.16 0.5 0.1", "LeafLight": "0.3 0.62 0.12", "Bark": "0.3 0.19 0.1",
    "Stone": "0.6 0.56 0.48", "Concrete": "0.74 0.74 0.72", "Steel": "0.6 0.64 0.69",
    "Lamp": "1 0.88 0.64",
}


# --------------------------------------------------------------------------- shapes

def ball(detail):
    """The corners and triangles of a ball of radius 1 (an icosahedron, each triangle split
    into four `detail` times)."""
    t = (1 + math.sqrt(5)) / 2
    corners = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t),
               (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    triangles = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4),
                 (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8),
                 (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]

    def unit(p):
        d = math.sqrt(p[0] ** 2 + p[1] ** 2 + p[2] ** 2)
        return (p[0] / d, p[1] / d, p[2] / d)

    corners = [unit(p) for p in corners]
    for _ in range(detail):
        middle = {}

        def halfway(a, b):
            key = (min(a, b), max(a, b))
            if key not in middle:
                p, q = corners[a], corners[b]
                corners.append(unit(((p[0] + q[0]) / 2, (p[1] + q[1]) / 2, (p[2] + q[2]) / 2)))
                middle[key] = len(corners) - 1
            return middle[key]

        split = []
        for a, b, c in triangles:
            ab, bc, ca = halfway(a, b), halfway(b, c), halfway(c, a)
            split += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
        triangles = split
    return corners, triangles


def blob(mesh, centre, size, material, detail, rng, lumps=.12, smooth=True, flat_bottom=None):
    """A lumpy ball: a tree crown, a bush or a rock. size = (x, y, z) radius; lumps = how
    uneven it is; smooth = soft shading (leaves) or flat faces (rocks); flat_bottom = cut
    off below this height (rocks sit flat on the ground)."""
    corners, triangles = ball(detail)
    # A few random bumps pull the surface in and out.
    bumps = [(rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))
             for _ in range(7)]
    points = []
    for x, y, z in corners:
        push = 1
        for bx, by, bz, strength in bumps:
            near = max(0, x * bx + y * by + z * bz)
            push += lumps * strength * near * near
        p = [centre[0] + x * size[0] * push, centre[1] + y * size[1] * push,
             centre[2] + z * size[2] * push]
        if flat_bottom is not None:
            p[1] = max(flat_bottom, p[1])
        points.append(tuple(p))
    mesh.part(80 if smooth else 12)
    for a, b, c in triangles:
        triangle = [points[a], points[b], points[c]]
        middle = [sum(p[k] for p in triangle) / 3 - centre[k] for k in range(3)]
        mesh.face(triangle, material, middle)


def trunk(mesh, height, bottom_radius, top_radius, lean=(0, 0), segments=8):
    """A tree trunk: a tapered tube that flares a little at the ground."""
    rings = []
    for y, r in ((0, bottom_radius * 1.35), (height * .12, bottom_radius), (height, top_radius)):
        t = y / height
        rings.append([(lean[0] * t + r * math.cos(k * math.tau / segments), y,
                       lean[1] * t + r * math.sin(k * math.tau / segments)) for k in range(segments)])
    mesh.part(70)
    for lower, upper in zip(rings, rings[1:]):
        for k in range(segments):
            j = (k + 1) % segments
            quad = [lower[k], lower[j], upper[j], upper[k]]
            mesh.face(quad, "Bark", (quad[0][0] + quad[1][0], 0, quad[0][2] + quad[1][2]))


# --------------------------------------------------------------------------- the models

def tree(variant, detail):
    """Three cartoon trees: a round one, a tall one and a wide one. Each crown is a few
    overlapping leafy balls, the top one a lighter green (as if in the sun)."""
    mesh = Mesh()
    rng = random.Random(40 + variant)
    if variant == 0:
        trunk(mesh, 3.3, .24, .17)
        crown = [((0, 4.5, 0), (2.0, 1.65, 2.0), "Leaf"), ((1.25, 3.95, .5), (1.3, 1.1, 1.3), "Leaf"),
                 ((-1.15, 4.1, -.6), (1.35, 1.15, 1.35), "Leaf"), ((.15, 5.55, .1), (1.3, 1.1, 1.3), "LeafLight")]
    elif variant == 1:
        trunk(mesh, 3.6, .22, .15, (.1, 0))
        crown = [((0, 4.4, 0), (1.65, 1.5, 1.65), "Leaf"), ((.2, 5.6, 0), (1.35, 1.35, 1.35), "Leaf"),
                 ((.05, 6.65, .05), (.95, 1.0, .95), "LeafLight")]
    else:
        trunk(mesh, 2.9, .26, .18, (-.1, .05))
        crown = [((-1.3, 3.85, 0), (1.5, 1.2, 1.45), "Leaf"), ((1.3, 3.95, .3), (1.55, 1.25, 1.5), "Leaf"),
                 ((.3, 3.75, 1.2), (1.2, 1.0, 1.2), "Leaf"), ((0, 4.85, -.3), (1.7, 1.25, 1.65), "LeafLight")]
    for centre, size, material in crown:
        blob(mesh, centre, size, material, detail, rng, .14)
    return mesh


def bush():
    mesh = Mesh()
    rng = random.Random(7)
    blob(mesh, (0, .55, 0), (.95, .7, .9), "Leaf", 1, rng, .14)
    blob(mesh, (.6, .45, .25), (.6, .5, .6), "Leaf", 1, rng, .14)
    blob(mesh, (-.2, .9, -.1), (.6, .5, .6), "LeafLight", 1, rng, .14)
    return mesh


def rock():
    """A chunky boulder with flat faces, sitting flat on the ground."""
    mesh = Mesh()
    rng = random.Random(3)
    blob(mesh, (0, .5, 0), (1.05, .8, .85), "Stone", 1, rng, .3, smooth=False, flat_bottom=0)
    blob(mesh, (.75, .3, .35), (.5, .42, .45), "Stone", 0, rng, .3, smooth=False, flat_bottom=0)
    return mesh


def grass_tuft():
    """A small clump of broad grass blades (each blade is drawn on both sides)."""
    mesh = Mesh()
    rng = random.Random(11)
    mesh.part(80)
    for blade in range(7):
        angle = blade * math.tau / 7 + rng.uniform(-.3, .3)
        out = rng.uniform(.05, .22)
        height = rng.uniform(.28, .5)
        width = rng.uniform(.05, .08)
        base = (math.cos(angle) * out, 0, math.sin(angle) * out)
        side = (-math.sin(angle) * width, 0, math.cos(angle) * width)
        tip = (base[0] + math.cos(angle) * height * .5, height, base[2] + math.sin(angle) * height * .5)
        left = (base[0] - side[0], 0, base[2] - side[2])
        right = (base[0] + side[0], 0, base[2] + side[2])
        mesh.face([left, right, tip], "LeafLight")
        mesh.face([right, left, tip], "LeafLight")
    return mesh


def barrier():
    """One 4 m block of the concrete road barrier (the classic sloped profile), a little
    shorter than 4 m so the joints between blocks show."""
    mesh = Mesh()
    # Half of the profile, from the ground up: (distance from the middle, height).
    half = [(.32, 0), (.32, .1), (.18, .36), (.1, .82), (0, .84)]
    profile = half + [(-x, y) for x, y in reversed(half[:-1])]
    z0, z1 = .03, 3.97
    mesh.part(35)
    for (xa, ya), (xb, yb) in zip(profile, profile[1:]):
        quad = [(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)]
        mesh.face(quad, "Concrete", ((xa + xb), 1, 0))
    for z, direction in ((z0, -1), (z1, 1)):
        mesh.face([(x, y, z) for x, y in profile], "Concrete", (0, 0, direction))
    return mesh


def streetlight():
    """A streetlight: a sturdy pole, an arm that curves out over the road (toward -x) and a
    lamp head. The lamp is at (-2.25, 8.3, 0), where the game puts its night light."""
    mesh = Mesh()
    mesh.tube((0, 0, 0), (0, .5, 0), .2, "Steel", 10)                    # the foot
    mesh.tube((0, .5, 0), (0, 7.7, 0), .11, "Steel", 8)
    previous = (0, 7.7, 0)
    for step in range(1, 9):
        t = step / 8
        angle = t * math.pi / 2
        point = (-.9 * (1 - math.cos(angle)) - 1.35 * t * t, 7.7 + .75 * math.sin(angle), 0)
        mesh.tube(previous, point, .085, "Steel", 8)
        previous = point
    head = (-2.25, 8.42, 0)
    mesh.box(head, (.95, .16, .42), "Steel")
    mesh.box((head[0], head[1] - .1, 0), (.72, .06, .3), "Lamp")
    return mesh


def main():
    os.makedirs(FOLDER, exist_ok=True)
    write_material_list(FOLDER, COLOURS, "Roadside.mtl")
    models = {
        "Tree0": tree(0, 2), "Tree0_Far": tree(0, 1),
        "Tree1": tree(1, 2), "Tree1_Far": tree(1, 1),
        "Tree2": tree(2, 2), "Tree2_Far": tree(2, 1),
        "Bush": bush(), "Rock": rock(), "GrassTuft": grass_tuft(),
        "Barrier": barrier(), "Streetlight": streetlight(),
    }
    for name, mesh in models.items():
        triangles = mesh.save(FOLDER, name, materials=MATERIALS, library="Roadside.mtl", readable=True)
        print("%-12s %5d triangles" % (name, triangles))


if __name__ == "__main__":
    main()
