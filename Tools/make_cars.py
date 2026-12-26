"""Makes the 3D models of every car in the game: the player's yellow coupe and the ten
traffic vehicles. The style is chunky and clean (like the app icon), made for the cartoon
shading and the dark outlines of the game.

Usage:  python Tools/make_cars.py
Needs only Python (no extra packages).

For each vehicle it writes three files into Car Game/Assets/RoadSway/Resources:
  <Name>.obj          the car (shown when it is near)
  <Name>_Far.obj      a simple version (shown far away, and used for the shadow on phones)
  <Name>_Outline.obj  a smooth one-piece hull (drawn inflated and dark as the cartoon outline)

Sizes are in metres. x = right, y = up, z = forward; the car stands on y = 0 and is centred.
The parts of a car use these material names, which the game replaces with its own materials
(HighwayWorld.Cars.cs, Finish): Paint, Trim (white enamel), Glass, Dark, Rubber, Alloy, Tail
(red lamps), Lamp (white lamps), Amber.

The sizes at the bottom of this file (SIZES) must match FleetSize in HighwayWorld.Cars.cs.
"""
import math
import os
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway", "Resources")
MATERIALS = ["Paint", "Trim", "Glass", "Dark", "Rubber", "Alloy", "Tail", "Lamp", "Amber"]

# The "distance to the window edge" of every point that is not on a window.
FAR_FROM_EDGE = (9.0, 9.0)


# --------------------------------------------------------------------------- small maths

def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def length(a):
    return math.sqrt(dot(a, a))


def polygon_normal(points):
    """Newell's method: the normal of a (nearly) flat polygon, its length is twice the area."""
    n = [0.0, 0.0, 0.0]
    for i, p in enumerate(points):
        q = points[(i + 1) % len(points)]
        n[0] += (p[1] - q[1]) * (p[2] + q[2])
        n[1] += (p[2] - q[2]) * (p[0] + q[0])
        n[2] += (p[0] - q[0]) * (p[1] + q[1])
    return tuple(n)


def centre(points):
    return tuple(sum(p[k] for p in points) / len(points) for k in range(3))


def curve(keys, z):
    """A smooth curve through (z, value) keys (Catmull-Rom); flat beyond the ends."""
    if z <= keys[0][0]:
        return keys[0][1]
    if z >= keys[-1][0]:
        return keys[-1][1]
    for i in range(len(keys) - 1):
        z0, v0 = keys[i]
        z1, v1 = keys[i + 1]
        if z <= z1:
            before = keys[i - 1] if i > 0 else (z0 - (z1 - z0), v0)
            after = keys[i + 2] if i + 2 < len(keys) else (z1 + (z1 - z0), v1)
            m0 = (v1 - before[1]) / (z1 - before[0]) * (z1 - z0)
            m1 = (after[1] - v0) / (after[0] - z0) * (z1 - z0)
            t = (z - z0) / (z1 - z0)
            return (
                (2 * t**3 - 3 * t**2 + 1) * v0
                + (t**3 - 2 * t**2 + t) * m0
                + (-2 * t**3 + 3 * t**2) * v1
                + (t**3 - t**2) * m1
            )
    return keys[-1][1]


# --------------------------------------------------------------------------- mesh

class Mesh:
    """Collects faces. Each part of the car is a "group"; inside a group the shading is smooth
    across edges flatter than the group's crease angle, between groups edges are sharp."""

    def __init__(self):
        self.faces = []      # (material, [points], group)
        self.creases = {}    # group -> crease angle in degrees
        self.group = 0

    def part(self, crease=50):
        """Starts a new part."""
        self.group += 1
        self.creases[self.group] = crease
        return self.group

    def face(self, points, material, outward=None, edge=None):
        """Adds a polygon. `outward` (a direction) makes sure it faces the right way.
        `edge` (windows only): for each point, how far it is from the window's edge in metres,
        as (across, along); the game's glass shader draws the dark window frame with it."""
        clean, clean_edge = [], []
        for index, p in enumerate(points):
            p = (float(p[0]), float(p[1]), float(p[2]))
            if not clean or length(sub(p, clean[-1])) > 1e-6:
                clean.append(p)
                clean_edge.append(edge[index] if edge else FAR_FROM_EDGE)
        if len(clean) > 1 and length(sub(clean[0], clean[-1])) < 1e-6:
            clean.pop()
            clean_edge.pop()
        if len(clean) < 3 or material is None:
            return
        normal = polygon_normal(clean)
        if length(normal) < 1e-10:
            return
        if outward is not None and dot(normal, outward) < 0:
            clean.reverse()
            clean_edge.reverse()
        self.faces.append((material, clean, self.group, clean_edge))

    # ---- shapes

    def loft(self, loops, material_of, cap_start=None, cap_end=None, edge_of=None):
        """A skin over a row of cross-sections (each a closed loop with the same number of
        points). material_of(section, segment) names the material (None = no face).
        edge_of(section, point) gives the window-edge distances of a point (see face)."""
        count = len(loops[0])
        for i in range(len(loops) - 1):
            middle = centre(loops[i] + loops[i + 1])
            for j in range(count):
                k = (j + 1) % count
                quad = [loops[i][j], loops[i][k], loops[i + 1][k], loops[i + 1][j]]
                material = material_of(i, j)
                edge = None
                if edge_of and material == "Glass":
                    edge = [edge_of(i, j), edge_of(i, k), edge_of(i + 1, k), edge_of(i + 1, j)]
                self.face(quad, material, sub(centre(quad), middle), edge)
        for loop, material, direction in ((loops[0], cap_start, -1), (loops[-1], cap_end, 1)):
            if material is None:
                continue
            c = centre(loop)
            for j in range(count):
                self.face([c, loop[j], loop[(j + 1) % count]], material, (0, 0, direction))

    def box(self, c, size, material, skip=()):
        """A plain box. `skip` lists faces to leave out: '-x', '+x', '-y', '+y', '-z', '+z'."""
        self.part(30)
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        corners = {
            (sx, sy, sz): (c[0] + sx * hx, c[1] + sy * hy, c[2] + sz * hz)
            for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)
        }
        for axis, name in ((0, "x"), (1, "y"), (2, "z")):
            for sign in (-1, 1):
                if ("+" if sign > 0 else "-") + name in skip:
                    continue
                others = [k for k in range(3) if k != axis]
                quad = []
                for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    key = [0, 0, 0]
                    key[axis] = sign
                    key[others[0]] = a
                    key[others[1]] = b
                    quad.append(corners[tuple(key)])
                outward = [0, 0, 0]
                outward[axis] = sign
                self.face(quad, material, outward)

    def tube(self, a, b, radius, material, segments=10, cap=None, crease=50):
        """A cylinder from a to b; `cap` is the material of the end at b (None = open)."""
        self.part(crease)
        axis = sub(b, a)
        d = length(axis)
        axis = (axis[0] / d, axis[1] / d, axis[2] / d)
        helper = (0, 1, 0) if abs(axis[1]) < .9 else (1, 0, 0)
        u = cross(axis, helper)
        ul = length(u)
        u = (u[0] / ul, u[1] / ul, u[2] / ul)
        v = cross(axis, u)

        def ring(base, r):
            return [tuple(base[k] + r * (u[k] * math.cos(t) + v[k] * math.sin(t)) for k in range(3))
                    for t in (i * math.tau / segments for i in range(segments))]

        start, end = ring(a, radius), ring(b, radius)
        for i in range(segments):
            j = (i + 1) % segments
            quad = [start[i], start[j], end[j], end[i]]
            self.face(quad, material, sub(centre(quad), centre(start + end)))
        if cap:
            self.part(30)
            for i in range(segments):
                self.face([b, end[i], end[(i + 1) % segments]], cap, axis)

    def wheel(self, x, z, radius, width, detail):
        """A tyre with an alloy wheel on its outer side. x is the middle of the tyre."""
        side = 1 if x > 0 else -1
        segments = 20 if detail >= 1 else 12 if detail >= .5 else 8
        # Tyre: a rounded profile turned around the axle. (offset across the width, radius)
        profile = [(-.5, .55), (-.5, .9), (-.38, 1), (.38, 1), (.5, .9), (.5, .68)]
        self.part(60)
        for (o0, r0), (o1, r1) in zip(profile, profile[1:]):
            for i in range(segments):
                t0, t1 = i * math.tau / segments, (i + 1) * math.tau / segments
                quad = [(x + side * o * width, radius + r * radius * math.cos(t), z + r * radius * math.sin(t))
                        for o, r, t in ((o0, r0, t0), (o1, r1, t0), (o1, r1, t1), (o0, r0, t1))]
                mid = centre(quad)
                self.face(quad, "Rubber", (side * (o0 + o1), mid[1] - radius, mid[2] - z))
        # The wheel itself: a dark dish with a bright rim and five thick spokes.
        outer = x + side * width * .5
        self.part(30)
        rim = [(outer - side * .01, radius + .68 * radius * math.cos(i * math.tau / segments),
                z + .68 * radius * math.sin(i * math.tau / segments)) for i in range(segments)]
        hub = (outer - side * .03, radius, z)
        for i in range(segments):
            self.face([hub, rim[i], rim[(i + 1) % segments]], "Dark", (side, 0, 0))
        if detail >= .5:
            face_x = outer + side * .004
            for i in range(segments):
                t0, t1 = i * math.tau / segments, (i + 1) * math.tau / segments
                self.face([(face_x, radius + r * radius * math.cos(t), z + r * radius * math.sin(t))
                           for r, t in ((.56, t0), (.68, t0), (.68, t1), (.56, t1))], "Alloy", (side, 0, 0))
            for spoke in range(5):
                t = spoke * math.tau / 5
                self.face([(face_x, radius + r * radius * math.cos(t + a), z + r * radius * math.sin(t + a))
                           for r, a in ((.1, -.75), (.6, -.2), (.6, .2), (.1, .75))], "Alloy", (side, 0, 0))

    def strip(self, height_at, x0, x1, z0, z1, material, steps=8, columns=2, lift=.012):
        """A painted stripe lying on a surface: height_at(x, z) is the surface's height."""
        self.part(60)
        for i in range(steps):
            za, zb = z0 + (z1 - z0) * i / steps, z0 + (z1 - z0) * (i + 1) / steps
            for k in range(columns):
                xa, xb = x0 + (x1 - x0) * k / columns, x0 + (x1 - x0) * (k + 1) / columns
                self.face([(xa, height_at(xa, za) + lift, za), (xb, height_at(xb, za) + lift, za),
                           (xb, height_at(xb, zb) + lift, zb), (xa, height_at(xa, zb) + lift, zb)],
                          material, (0, 1, 0))

    # ---- output

    def save(self, folder, name, one_material=None, materials=None, library="Cars.mtl",
             readable=False):
        """Writes <name>.obj with smooth normals. one_material: everything in that material and
        shaded completely smooth (the outline hull). materials: the material names in the order
        to write them (default: the car materials); library: the .mtl file that lists them.
        readable: the game may read the mesh (needed for models it merges together)."""
        normals, areas = [], []
        for _, points, _, _ in self.faces:
            n = polygon_normal(points)
            d = length(n)
            normals.append((n[0] / d, n[1] / d, n[2] / d))
            areas.append(d)
        # Faces that meet at a point (inside one part, or everywhere for the outline hull).
        meeting = {}
        for index, (_, points, group, _) in enumerate(self.faces):
            for p in points:
                key = (0 if one_material else group, round(p[0], 4), round(p[1], 4), round(p[2], 4))
                meeting.setdefault(key, []).append(index)
        vertex_ids, normal_ids, vertex_lines, normal_lines = {}, {}, [], []
        edge_ids, edge_lines = {}, []
        by_material = {}
        for index, (material, points, group, edges) in enumerate(self.faces):
            limit = -1 if one_material else math.cos(math.radians(self.creases.get(group, 50)))
            corners = []
            for p, edge in zip(points, edges):
                key = (0 if one_material else group, round(p[0], 4), round(p[1], 4), round(p[2], 4))
                total = [0.0, 0.0, 0.0]
                for other in meeting[key]:
                    if dot(normals[other], normals[index]) >= limit:
                        for k in range(3):
                            total[k] += normals[other][k] * areas[other]
                d = length(total) or 1
                # Unity mirrors .obj files left-right when it imports them, so they are written
                # mirrored here (x negated, corners in reverse order) and come out as built.
                normal = (round(-total[0] / d, 4), round(total[1] / d, 4), round(total[2] / d, 4))
                vertex = (round(-p[0], 5), round(p[1], 5), round(p[2], 5))
                if vertex not in vertex_ids:
                    vertex_ids[vertex] = len(vertex_lines) + 1
                    vertex_lines.append("v %.5f %.5f %.5f" % vertex)
                if normal not in normal_ids:
                    normal_ids[normal] = len(normal_lines) + 1
                    normal_lines.append("vn %.4f %.4f %.4f" % normal)
                edge = (round(edge[0], 3), round(edge[1], 3))
                if edge not in edge_ids:
                    edge_ids[edge] = len(edge_lines) + 1
                    edge_lines.append("vt %.3f %.3f" % edge)
                corners.append("%d/%d/%d" % (vertex_ids[vertex], edge_ids[edge], normal_ids[normal]))
            by_material.setdefault(one_material or material, []).append(
                "f " + " ".join(reversed(corners)))
        lines = ["# Made by a script in Tools/ (see make_cars.py)", "mtllib " + library, "o " + name]
        lines += vertex_lines + edge_lines + normal_lines
        for material in materials or MATERIALS:
            if material in by_material:
                lines.append("usemtl " + material)
                lines += by_material[material]
        os.makedirs(folder, exist_ok=True)
        path = os.path.join(folder, name + ".obj")
        with open(path, "w", encoding="ascii", newline="\n") as f:
            f.write("\n".join(lines) + "\n")
        write_meta(path, readable)
        triangles = sum(len(points) - 2 for _, points, _, _ in self.faces)
        return triangles


META = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName:
    animationImportErrors:
    animationImportWarnings:
    animationRetargetingWarnings:
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: {readable}
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 4
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName:
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def write_meta(path, readable=False):
    """Unity's import settings for a model (its own normals are used). An existing .meta keeps
    its GUID, so the game keeps finding the file."""
    meta = path + ".meta"
    guid = uuid.uuid4().hex
    if os.path.exists(meta):
        for line in open(meta, encoding="utf-8"):
            if line.startswith("guid:"):
                guid = line.split(":")[1].strip()
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(META.format(guid=guid, readable=1 if readable else 0))


# --------------------------------------------------------------------------- car parts

# How many points each stretch of a cross-section has: bottom, bottom corner, side, top
# corner, top (for one half; the other half mirrors it).
FINE = (3, 2, 4, 4, 5)
COARSE = (1, 1, 2, 2, 2)


def section(z, half_width, bottom, top, counts, top_radius=.12, bottom_radius=.06, crown=.03,
            lean=.05, bulge=.02):
    """One cross-section of a body: a rounded box shape, a little narrower at the top (lean),
    with a slightly domed top (crown) and curved sides (bulge)."""
    height = max(.02, top - bottom)
    top = bottom + height
    lean = min(lean, half_width * .6)
    rb = min(bottom_radius, height * .45, half_width * .45)
    rt = min(top_radius, height * .45, (half_width - lean) * .45)
    nb, ncb, ns, nct, nt = counts
    half = []
    for i in range(nb):
        half.append(((half_width - rb) * i / nb, bottom))
    for i in range(ncb):
        a = math.radians(-90 + 90 * i / ncb)
        half.append((half_width - rb + rb * math.cos(a), bottom + rb + rb * math.sin(a)))
    x0, y0, x1, y1 = half_width, bottom + rb, half_width - lean, top - rt
    for i in range(ns):
        t = i / ns
        half.append((x0 + (x1 - x0) * t + bulge * math.sin(math.pi * t), y0 + (y1 - y0) * t))
    for i in range(nct):
        a = math.radians(90 * i / nct)
        half.append((half_width - lean - rt + rt * math.cos(a), top - rt + rt * math.sin(a)))
    flat = half_width - lean - rt
    for i in range(nt + 1):
        x = flat * (1 - i / nt)
        half.append((x, top + (crown * (1 - (x / flat) ** 2) if flat > 1e-6 else 0)))
    return [(x, y, z) for x, y in half] + [(-x, y, z) for x, y in reversed(half[1:-1])]


def stretch_of(segment, counts):
    """Which stretch of the cross-section a segment belongs to: 'bottom', 'bottom corner',
    'side', 'top corner' or 'top' (the same on both halves)."""
    nb, ncb, ns, nct, nt = counts
    half_segments = nb + ncb + ns + nct + nt
    if segment >= half_segments:
        segment = 2 * half_segments - 1 - segment
    for name, n in (("bottom", nb), ("bottom corner", ncb), ("side", ns), ("top corner", nct)):
        if segment < n:
            return name, segment, n
        segment -= n
    return "top", segment, nt


class Car:
    """Builds one vehicle from a description (see the vehicles at the bottom of the file)."""

    def __init__(self, detail):
        self.mesh = Mesh()
        self.detail = detail              # 1 = the full car, less = simpler
        self.counts = FINE if detail >= 1 else COARSE
        self.full = detail >= 1

    def positions(self, rear, front, step, axles=(), arch=0.0, extra=()):
        """Where to put cross-sections between rear and front: evenly, plus extra ones around
        the wheel arches (so they are round) and at the rounded ends."""
        step = step / max(.35, self.detail)
        zs = [rear + (front - rear) * i / max(1, round((front - rear) / step))
              for i in range(max(1, round((front - rear) / step)) + 1)]
        arch_points = 8 if self.full else 4
        for axle in axles:
            zs += [axle + arch * math.cos(math.pi * k / arch_points) for k in range(arch_points + 1)]
        for end, sign in ((rear, 1), (front, -1)):
            zs += [end + sign * d for d in (.03, .08, .16)]
        zs += list(extra)
        zs = sorted(z for z in zs if rear - 1e-6 <= z <= front + 1e-6)
        kept = []
        for z in zs:
            if not kept or z - kept[-1] > .025:
                kept.append(z)
        return kept

    def body(self, rear, front, width, top, floor, axles=(), wheel=.36, cladding=0, paint="Paint",
             top_radius=.12, lean=.05, crown=.03, end_radius=.2, step=.3, bulge=.02,
             bottom_radius=.07):
        """The lower body: a skin over cross-sections from the rear bumper to the nose.
        width and top are curves (lists of (z, value)). The floor rises over each axle to make
        the wheel arches. cladding = how many side strips (from the bottom) are dark plastic."""
        arch = wheel + .07

        def shape(z):
            w, yt, yb = curve(width, z), curve(top, z), floor
            for axle in axles:
                if abs(z - axle) < arch:
                    yb = max(yb, wheel + math.sqrt(arch * arch - (z - axle) ** 2))
            # Rounded ends: the last 20 cm pull in like the corner of a rounded box.
            inside = min(z - rear, front - z)
            if inside < end_radius:
                t = 1 - inside / end_radius
                pull = end_radius * (1 - math.sqrt(max(0, 1 - t * t)))
                w -= pull * .9
                yt -= pull * .45
                yb += pull * .35
            return w, yb, yt

        zs = self.positions(rear, front, step, axles, arch)
        loops = [section(z, *shape(z), self.counts, top_radius, bottom_radius, crown, lean, bulge)
                 for z in zs]

        def material(i, j):
            name, index, _ = stretch_of(j, self.counts)
            if name == "bottom":
                return "Dark"             # the underside
            if name == "side" and index < cladding:
                return "Dark"
            return paint

        self.mesh.part(55)
        self.mesh.loft(loops, material, paint, paint)

        def height_at(x, z):
            w, yb, yt = shape(z)
            flat = max(1e-6, w - min(lean, w * .6) - min(top_radius, (yt - yb) * .45))
            return yt + crown * (1 - min(1, abs(x) / flat) ** 2)

        return height_at

    def cabin(self, base, roof, width, glass_rear, glass_front, pillars=(), lean=.16,
              top_radius=.1, crown=.035, roof_material="Paint", step=.22):
        """The glass house on top of the body. base(z) is the body's deck height; roof and
        width are curves. Between glass_rear and glass_front the top is the painted roof,
        outside it the rear window and windscreen. pillars: (z0, z1, material) painted posts."""
        rear, front = roof[0][0], roof[-1][0]
        zs = self.positions(rear, front, step, extra=[glass_rear, glass_front]
                            + [z for p in pillars for z in p[:2]])

        def loop(z):
            bottom = base(0, z) - .05
            return section(z, curve(width, z), bottom, max(bottom + .02, curve(roof, z)),
                           self.counts, top_radius, .01, crown, lean, .012)

        loops = [loop(z) for z in zs]

        def material(i, j):
            name, index, n = stretch_of(j, self.counts)
            z = (zs[i] + zs[i + 1]) * .5
            if name in ("bottom", "bottom corner"):
                return None
            on_roof = glass_rear < z < glass_front
            if name == "top":
                return roof_material if on_roof else "Glass"
            if name == "top corner":
                return roof_material
            if not on_roof:
                return roof_material          # the body-coloured corner posts beside the windows
            for z0, z1, post in pillars:
                if z0 <= z <= z1:
                    return post
            return "Glass" if index > 0 else roof_material

        # Where the side windows start and end: the glass ends and both edges of every post.
        nb, ncb, ns, nct, nt = self.counts
        half_points = nb + ncb + ns + nct + nt + 1
        borders = [glass_rear, glass_front] + [z for post in pillars for z in post[:2]]

        def edge_of(i, j):
            """How far a point of the glass house is from the edge of its window (metres)."""
            z = zs[i]
            half_index = j if j < half_points else 2 * half_points - 2 - j
            bottom = base(0, z) - .05
            top = max(bottom + .02, curve(roof, z))
            w = curve(width, z)
            top_start = nb + ncb + ns + nct
            if half_index >= top_start:
                # Rear window or windscreen: across from the corner post, along from its ends.
                flat = max(0, w - min(lean, w * .6) - min(top_radius, (top - bottom) * .45))
                across = (half_index - top_start) / nt * flat
                if z <= glass_rear:
                    along = min(z - rear, glass_rear - z)
                else:
                    along = min(z - glass_front, front - z)
                return across, max(0, along) * 1.15
            # Side window: along the car to the nearest post, up from the sill and down from the roof.
            k = half_index - (nb + ncb)
            side = max(.05, top - bottom) * .8
            # (Counted double: the small side windows get a frame half as thick.)
            return (min(abs(z - b) for b in borders) * 2,
                    max(0, min(k - 1, ns - k)) / ns * side * 2)

        self.mesh.part(48)
        self.mesh.loft(loops, material, edge_of=edge_of)

        def height_at(x, z):
            w = curve(width, z)
            bottom = base(0, z) - .05
            top = max(bottom + .02, curve(roof, z))
            flat = max(1e-6, w - min(lean, w * .6) - min(top_radius, (top - bottom) * .45))
            return top + crown * (1 - min(1, abs(x) / flat) ** 2)

        return height_at

    def wheels(self, half_width, axles, radius, width=.26, inset=.02):
        for axle in axles:
            for side in (-1, 1):
                self.mesh.wheel(side * (half_width - width * .5 - inset), axle, radius, width,
                                self.detail)

    def lamps(self, z, sign, half_width, y, material, size=(.34, .1), gap=.0, depth=.035):
        """Two lamps at the corners of the front (sign 1) or rear (sign -1) face."""
        for side in (-1, 1):
            self.mesh.box((side * (half_width - size[0] * .5 - .1 - gap), y, z + sign * depth * .4),
                          (size[0], size[1], depth), material)

    def mirrors(self, half_width, y, z, paint="Paint"):
        if not self.full:
            return
        for side in (-1, 1):
            self.mesh.box((side * (half_width + .05), y, z), (.15, .09, .1), paint)


# --------------------------------------------------------------------------- the vehicles

def coupe(detail):
    """The player's car: a wide muscle coupe (4.45 m long, 1.9 m wide) like the app icon."""
    car = Car(detail)
    m = car.mesh
    rear, front = -2.225, 2.225
    width = [(rear, .915), (-1.5, .955), (-.5, .92), (.6, .9), (1.45, .935), (front, .9)]
    # Deck height: a raised spoiler lip at the tail, a flat boot, a long bonnet sloping down.
    top = [(rear, .93), (-2.1, .935), (-1.86, .865), (-1.2, .845), (.7, .84), (1.5, .78), (front, .68)]
    axles = [-1.36, 1.38]
    deck = car.body(rear, front, width, top, .2, axles, .355, lean=.07, crown=.035,
                    top_radius=.14, end_radius=.22, bulge=.03, bottom_radius=.17)
    roof = [(-1.62, .8), (-1.25, .98), (-.62, 1.235), (-.15, 1.275), (.3, 1.255), (.68, 1.06),
            (1.0, .8)]
    cabin_width = [(-1.62, .8), (-.6, .8), (.4, .8), (1.0, .8)]
    top_of_roof = car.cabin(deck, roof, cabin_width, -.62, .3,
                            pillars=[(-.62, -.5, "Paint"), (-.02, .06, "Dark")], lean=.2)
    # Wide rear tyres that show below the tucked-in body, like the app icon.
    car.wheels(.975, [axles[0]], .355, .34, .0)
    car.wheels(.94, [axles[1]], .345, .28, .0)
    # The black tail panel with the lamps, the plate and the bumper underneath.
    m.box((0, .66, rear - .0), (1.56, .2, .05), "Dark")
    for side in (-1, 1):
        for k, x in enumerate((.36, .6)):
            m.box((side * x, .665, rear - .03), (.2, .1, .03), "Tail")
        m.box((side * .86, .44, rear + .03), (.03, .07, .1), "Tail")
    m.box((0, .3, rear - .005), (.62, .2, .06), "Dark")
    for side in (-1, 1):
        m.box((side * .585, .27, rear + .0), (.42, .17, .05), "Dark")
    m.box((0, .47, rear - .03), (.36, .12, .02), "Alloy")
    if car.full:
        for side in (-1, 1):
            for x in (.5, .67):
                m.tube((side * x, .27, rear + .12), (side * x, .27, rear - .09), .058, "Alloy", 10,
                       "Dark")
    # Nose: lamps, grille and splitter.
    car.lamps(front, 1, .9, .56, "Lamp", (.36, .08))
    m.box((0, .42, front - .0), (1.2, .16, .05), "Dark")
    m.box((0, .24, front - .06), (1.7, .06, .2), "Dark")
    car.mirrors(.9, .93, .55)
    # Twin racing stripes over the bonnet, the roof and the boot.
    for side in (-1, 1):
        x0, x1 = side * .07, side * .31
        m.strip(deck, x0, x1, 1.02, front - .1, "Dark")
        m.strip(deck, x0, x1, rear + .06, -1.52, "Dark")
        m.strip(top_of_roof, x0, x1, -.58, .26, "Dark", 6)
    return car


def passenger(detail, kind):
    """The ordinary cars: hatchback, sedan, taxi (a sedan with a roof sign), SUV, pickup,
    panel van and a low sports car."""
    car = Car(detail)
    m = car.mesh
    spec = {
        #            length half-w deck  roof  wheel floor
        "hatch":    (3.95, .93, .9, 1.5, .33, .2),
        "sedan":    (4.6, .95, .88, 1.44, .34, .19),
        "taxi":     (4.6, .95, .88, 1.47, .34, .19),
        "suv":      (4.7, 1.0, 1.02, 1.76, .39, .27),
        "pickup":   (5.3, 1.02, 1.04, 1.82, .41, .3),
        "van":      (4.9, .98, 1.08, 1.95, .36, .24),
        "sport":    (4.35, .94, .8, 1.2, .34, .17),
    }[kind]
    total, half, deck_y, roof_y, wheel, floor = spec
    rear, front = -total / 2, total / 2
    tall = kind in ("suv", "pickup")
    axles = [rear + total * .2, front - total * .19]
    width = [(rear, half * .96), (rear + .7, half), (front - .8, half * .99), (front, half * .93)]
    nose = deck_y - (.1 if tall or kind == "van" else .15)
    if kind == "pickup":
        top = [(rear, deck_y), (.2, deck_y), (1.2, deck_y - .02), (front, nose)]
    elif kind in ("hatch", "suv", "van"):
        top = [(rear, deck_y + .02), (front - 1.3, deck_y), (front - .6, deck_y - .04), (front, nose)]
    else:
        top = [(rear, deck_y - .01), (rear + 1.0, deck_y + .01), (front - 1.3, deck_y),
               (front - .6, deck_y - .05), (front, nose)]
    deck = car.body(rear, front, width, top, floor, axles, wheel, cladding=2 if tall else 0,
                    lean=.05, top_radius=.13)
    # The glass house: (z, height) of its roof line, and where the painted roof is.
    if kind == "hatch":
        roof = [(rear + .12, deck_y), (rear + .5, roof_y - .12), (rear + .95, roof_y), (.35, roof_y - .01),
                (.75, roof_y - .22), (front - .95, deck_y - .02)]
        glass_rear, glass_front = rear + .95, .35
        posts = [(rear + .95, rear + 1.1, "Paint"), (-.28, -.2, "Dark")]
    elif kind == "suv":
        roof = [(rear + .1, deck_y), (rear + .38, roof_y - .1), (rear + .8, roof_y), (.4, roof_y - .02),
                (.85, roof_y - .26), (front - 1.0, deck_y - .02)]
        glass_rear, glass_front = rear + .8, .4
        posts = [(rear + .8, rear + .98, "Paint"), (-.75, -.67, "Dark"), (-.02, .06, "Dark")]
    elif kind == "van":
        # A panel van: windows only beside the driver, painted sides behind.
        roof = [(rear + .06, deck_y), (rear + .2, roof_y - .1), (rear + .5, roof_y),
                (front - 1.75, roof_y - .02), (front - 1.2, roof_y - .4), (front - .75, deck_y - .02)]
        glass_rear, glass_front = rear + .5, front - 1.75
        posts = [(rear + .5, -.35, "Paint"), (.2, .28, "Dark")]
    elif kind == "sport":
        roof = [(rear + .55, deck_y), (rear + 1.0, roof_y - .2), (rear + 1.65, roof_y),
                (.25, roof_y - .01), (.65, roof_y - .2), (front - 1.15, deck_y - .03)]
        glass_rear, glass_front = rear + 1.65, .25
        posts = [(rear + 1.65, rear + 1.78, "Paint")]
    elif kind == "pickup":
        roof = [(-.42, deck_y), (-.3, roof_y - .1), (-.05, roof_y), (.85, roof_y - .02),
                (1.3, roof_y - .28), (front - 1.02, deck_y - .03)]
        glass_rear, glass_front = -.05, .85
        posts = [(-.05, .08, "Paint"), (.42, .5, "Dark")]
    else:
        roof = [(rear + .78, deck_y), (rear + 1.2, roof_y - .16), (rear + 1.75, roof_y),
                (.3, roof_y - .01), (.72, roof_y - .22), (front - 1.0, deck_y - .03)]
        glass_rear, glass_front = rear + 1.75, .3
        posts = [(rear + 1.75, rear + 1.9, "Paint"), (-.3, -.22, "Dark")]
    cabin_half = half - .1
    cabin_width = [(roof[0][0], cabin_half), (roof[-1][0], cabin_half)]
    top_of_roof = car.cabin(deck, roof, cabin_width, glass_rear, glass_front, posts,
                            lean=.1 if kind == "van" else .14 if tall else .17)
    car.wheels(half, axles, wheel, .28 if tall else .25)
    # Rear: lamps at the corners, the plate and a dark bumper.
    lamp_y = deck_y - .17
    if kind == "van":
        for side in (-1, 1):
            m.box((side * (half - .22), lamp_y + .3, rear - .0), (.14, .5, .05), "Tail")
        m.box((0, deck_y + .1, rear - .005), (.03, 1.3, .02), "Dark")      # the rear doors' line
    elif kind in ("hatch", "suv"):
        for side in (-1, 1):
            m.box((side * (half - .17), lamp_y + .06, rear - .0), (.2, .3, .05), "Tail")
    elif kind == "pickup":
        for side in (-1, 1):
            m.box((side * (half - .1), lamp_y - .02, rear - .0), (.13, .36, .05), "Tail")
        m.box((0, lamp_y - .1, rear - .01), (1.3, .34, .03), "Paint")
    else:
        car.lamps(rear, -1, half, lamp_y, "Tail", (.44, .12))
    m.box((0, lamp_y - .18 if kind != "pickup" else floor + .28, rear - .02), (.36, .12, .02), "Alloy")
    m.box((0, floor + .13, rear + .0), (half * 1.9, .2, .07), "Dark")
    # Front: lamps, grille and bumper.
    car.lamps(front, 1, half, nose - .12, "Lamp", (.4, .1))
    m.box((0, nose - .16, front - .0), (half * .9, .12, .05), "Dark")
    m.box((0, floor + .13, front - .0), (half * 1.9, .2, .07), "Dark")
    car.mirrors(half - .04, deck_y + .1, front - (1.5 if kind != "pickup" else 1.45))
    if kind == "taxi":
        # The roof sign.
        m.box((0, roof_y + .1, -.3), (.5, .14, .2), "Lamp")
        m.box((0, roof_y + .03, -.3), (.56, .04, .26), "Dark")
    if kind == "suv" and car.full:
        for side in (-1, 1):
            m.box((side * (cabin_half - .3), roof_y + .07, -.75), (.05, .05, 2.0), "Dark")
    if kind == "sport":
        # A rear wing on two posts.
        m.box((0, deck_y + .24, rear + .2), (half * 1.8, .04, .26), "Dark")
        for side in (-1, 1):
            m.box((side * half * .55, deck_y + .12, rear + .22), (.05, .22, .12), "Dark")
    if kind == "pickup":
        # The open bed: a dark floor sunk between the painted side walls.
        m.strip(deck, -(half - .2), half - .2, rear + .16, -.52, "Dark", 4, 8, .02)
        if car.full:
            m.box((0, roof_y + .02, -.25), (cabin_half * 1.5, .05, .06), "Dark")
    return car


def truck(detail, semi):
    """The delivery truck (6.6 m) and the semi-trailer truck (13 m): a cab and a big box."""
    car = Car(detail)
    m = car.mesh
    if semi:
        total, half, box_half, box_top, wheel = 13.0, 1.22, 1.3, 3.72, .5
    else:
        total, half, box_half, box_top, wheel = 6.6, 1.1, 1.2, 3.0, .43
    rear, front = -total / 2, total / 2
    cab_rear = front - (2.3 if semi else 1.95)
    belt = 1.75 if semi else 1.5
    cab_top = 3.05 if semi else 2.45
    # The cab: a tall lower body with the windscreen band on top.
    width = [(cab_rear, half), (front, half * .97)]
    top = [(cab_rear, belt), (front - .5, belt), (front, belt - .06)]
    cab_axle = front - (1.35 if semi else 1.0)
    deck = car.body(cab_rear, front, width, top, .42, [cab_axle], wheel, cladding=1,
                    top_radius=.1, end_radius=.14, lean=.03, crown=.0, step=.5)
    roof = [(cab_rear + .02, cab_top), (front - .75, cab_top), (front - .42, cab_top - .12),
            (front - .1, belt + .02)]
    cabin_width = [(cab_rear, half - .03), (front, half - .05)]
    car.cabin(deck, roof, cabin_width, cab_rear - 1, front - .75,
              pillars=[(cab_rear - 1, front - 1.25, "Paint")], lean=.06, crown=.03, step=.5)
    if semi and car.full:
        # Wind deflector on the cab roof.
        m.box((0, cab_top + .2, cab_rear + .55), (half * 1.7, .4, .9), "Paint")
    # The cargo box (white) on a dark frame.
    box_rear, box_front = rear, cab_rear - (.75 if semi else .12)
    box_bottom = 1.2 if semi else .95
    flat = [(box_rear, box_half), (box_front, box_half)]
    car.body(box_rear, box_front, flat, [(box_rear, box_top), (box_front, box_top)], box_bottom,
             paint="Trim", top_radius=.07, bottom_radius=.05, end_radius=.07, lean=0, crown=0,
             bulge=0, step=1.5)
    m.box((0, box_bottom - .2, (box_rear + front - 1.2) / 2), (1.0, .4, front - 1.2 - box_rear), "Dark")
    # Wheels: one steering axle under the cab, the others under the box.
    if semi:
        drive = [cab_rear - .15, cab_rear - 1.45]
        trailer = [rear + 1.3, rear + 2.6, rear + 3.9]
        back = drive + trailer
    else:
        back = [rear + 1.6]
    car.wheels(half + .02, [cab_axle], wheel, .3)
    car.wheels(box_half - .02, back, wheel, .5 if detail >= .5 else .46)
    # Rear of the box: door line, lamps, bumper bar and mud flaps.
    if car.full:
        m.box((0, (box_bottom + box_top) / 2, rear - .005), (.03, box_top - box_bottom - .3, .02), "Dark")
        for side in (-1, 1):
            m.box((side * (box_half - .25), .62, rear + .5), (.44, .5, .03), "Dark")
    m.box((0, box_bottom - .28, rear + .04), (box_half * 1.9, .16, .1), "Alloy")
    for side in (-1, 1):
        m.box((side * (box_half - .26), box_bottom - .28, rear - .02), (.34, .12, .03), "Tail")
        m.box((side * (box_half - .12), box_top - .14, rear - .0), (.14, .08, .03), "Amber")
    m.box((0, box_bottom - .28, rear - .02), (.36, .11, .02), "Trim")
    # Front of the cab: lamps, grille and bumper.
    car.lamps(front, 1, half, .95, "Lamp", (.34, .14))
    m.box((0, 1.12, front - .0), (half * 1.1, .42, .05), "Dark")
    m.box((0, .56, front - .02), (half * 2.0, .3, .12), "Dark")
    car.mirrors(half, belt + .45, front - .5, "Dark")
    return car


def bus(detail):
    """The bus (11 m): a long body with a band of windows and a white stripe."""
    car = Car(detail)
    m = car.mesh
    total, half, wheel = 11.0, 1.27, .48
    rear, front = -total / 2, total / 2
    belt, roof_y = 1.55, 3.1
    width = [(rear, half * .98), (rear + .6, half), (front - .6, half), (front, half * .97)]
    axles = [rear + 2.7, front - 2.3]
    deck = car.body(rear, front, width, [(rear, belt), (front, belt)], .38, axles, wheel,
                    cladding=1, top_radius=.08, end_radius=.16, lean=.02, crown=0, step=.8, bulge=0)
    roof = [(rear + .05, belt), (rear + .22, roof_y - .18), (rear + .6, roof_y),
            (front - .9, roof_y), (front - .4, roof_y - .2), (front - .1, belt + .02)]
    cabin_width = [(rear, half - .03), (front, half - .04)]
    # A post between every pair of side windows.
    posts = []
    z = rear + .6
    while z < front - 1.6:
        posts.append((z, z + .14, "Paint"))
        z += 1.42
    car.cabin(deck, roof, cabin_width, rear + .6, front - .9, posts, lean=.05, crown=.04, step=.7)
    car.wheels(half, axles, wheel, .34)
    for side in (-1, 1):
        m.box((side * (half + .012), belt - .25, 0), (.03, .16, total - 1.6), "Trim")
        m.box((side * (half - .2), 1.02, rear - .0), (.18, .46, .05), "Tail")
    m.box((0, .88, rear - .0), (1.5, .5, .04), "Dark")
    m.box((0, .5, rear + .0), (half * 1.9, .24, .08), "Dark")
    m.box((0, 1.3, rear - .02), (.36, .12, .02), "Alloy")
    car.lamps(front, 1, half, .8, "Lamp", (.36, .14))
    m.box((0, .5, front - .0), (half * 1.9, .26, .1), "Dark")
    car.mirrors(half, belt + .75, front - .35, "Dark")
    if car.full:
        m.box((0, roof_y + .12, -1.0), (1.5, .2, 2.6), "Trim")           # the air conditioner
    return car


VEHICLES = {
    "PlayerCar/Apex": lambda detail: coupe(detail),
    "TrafficCars/Taxi": lambda detail: passenger(detail, "taxi"),
    "TrafficCars/SUV": lambda detail: passenger(detail, "suv"),
    "TrafficCars/Hatchback": lambda detail: passenger(detail, "hatch"),
    "TrafficCars/Pickup": lambda detail: passenger(detail, "pickup"),
    "TrafficCars/Sedan": lambda detail: passenger(detail, "sedan"),
    "TrafficCars/Delivery": lambda detail: truck(detail, False),
    "TrafficCars/Semi": lambda detail: truck(detail, True),
    "TrafficCars/Van": lambda detail: passenger(detail, "van"),
    "TrafficCars/Bus": lambda detail: bus(detail),
    "TrafficCars/Sport": lambda detail: passenger(detail, "sport"),
}

# Width and length (metres) of each vehicle's body. Keep FleetSize in HighwayWorld.Cars.cs
# (and Fleet() in Tests/RoadSway.CoreTests/Program.cs) the same.
SIZES = {
    "Apex": (1.9, 4.45),
    "Taxi": (1.9, 4.6),
    "SUV": (2.0, 4.7),
    "Hatchback": (1.86, 3.95),
    "Pickup": (2.04, 5.3),
    "Sedan": (1.9, 4.6),
    "Delivery": (2.4, 6.6),
    "Semi": (2.6, 13.0),
    "Van": (1.96, 4.9),
    "Bus": (2.54, 11.0),
    "Sport": (1.88, 4.35),
}


# The colours in Cars.mtl are only placeholders (how the models look in a 3D viewer): the game
# swaps every material for its own by name.
PLACEHOLDER = {
    "Paint": "0.8 0.8 0.8", "Trim": "0.93 0.94 0.96", "Glass": "0.03 0.08 0.2",
    "Dark": "0.02 0.02 0.03", "Rubber": "0.02 0.02 0.02", "Alloy": "0.6 0.64 0.69",
    "Tail": "1 0.02 0.02", "Lamp": "1 0.95 0.85", "Amber": "1 0.4 0.03",
}


def write_material_list(folder, colours=None, file="Cars.mtl"):
    """The .mtl file: the list of material names that the .obj files refer to (Unity needs it
    to give each part of a model its named material)."""
    lines = []
    for name, colour in (colours or PLACEHOLDER).items():
        lines += ["newmtl " + name, "Kd " + colour, "Ks 0.04 0.04 0.04", "Ns 60", ""]
    with open(os.path.join(folder, file), "w", encoding="ascii", newline="\n") as f:
        f.write("\n".join(lines))


def main():
    for folder in sorted({os.path.split(path)[0] for path in VEHICLES}):
        os.makedirs(os.path.join(RESOURCES, folder), exist_ok=True)
        write_material_list(os.path.join(RESOURCES, folder))
    for path, build in VEHICLES.items():
        folder, name = os.path.split(path)
        folder = os.path.join(RESOURCES, folder)
        near = build(1).mesh.save(folder, name)
        far = build(.4).mesh.save(folder, name + "_Far")
        hull = build(.6).mesh.save(folder, name + "_Outline", one_material="Dark")
        print("%-10s %5d triangles, far %4d, outline %4d" % (name, near, far, hull))


if __name__ == "__main__":
    main()
