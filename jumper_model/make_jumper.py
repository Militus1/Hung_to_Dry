# Builds a low-poly jumping spider (Phidippus-like) in Blender and renders preview views.
# Run: blender --background --python make_jumper.py
# Facing -Y, Z up. Every leg segment is its own object with its origin at the joint and parented to the segment before it,
# so the parts can later be hung on the game's spider bones.
import bpy, bmesh, math, os, random
from mathutils import Vector

OUT = os.path.dirname(os.path.abspath(__file__))
random.seed(7)
HAIR = .165        # share of the first design's hairs that are kept
PALP_HAIR = .80     # the feelers keep more: their fluff is part of the face
HAIR_WIDTH = 1.6    # and each kept hair is a bit thicker
LIFT = .15      # how far the body stands above the first design
HEAD_UP = .11   # extra height of the head over the abdomen
HEAD_TILT = 11  # degrees the face is tipped up
LEG_IN = .74    # how much of the legs' sideways reach is kept

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def mat(name, rgb, rough=0.85, metal=0.0, spec=0.3):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if "Specular IOR Level" in b.inputs:
        b.inputs["Specular IOR Level"].default_value = spec
    m.diffuse_color = (*rgb, 1)
    return m


BLACK = mat("chitin_black", (0.018, 0.014, 0.012))
BROWN = mat("chitin_brown", (0.075, 0.040, 0.022))
TAN = mat("band_tan", (0.30, 0.19, 0.10))
WHITE = mat("hair_white", (0.68, 0.64, 0.56))
ORANGE = mat("mark_orange", (0.62, 0.17, 0.025))
FANG = mat("chelicera_green", (0.015, 0.24, 0.16), rough=0.28, metal=0.7)
EYE = mat("eye", (0.002, 0.002, 0.004), rough=0.04, spec=0.9)
RED = mat("face_red", (0.78, 0.055, 0.006))
CREAM = mat("hair_cream", (0.80, 0.52, 0.16))
AMBER = mat("leg_amber", (0.36, 0.145, 0.030), rough=0.6)
RUSSET = mat("leg_russet", (0.17, 0.052, 0.016), rough=0.6)
PALE = mat("leg_pale", (0.66, 0.50, 0.27), rough=0.6)
BLUEGREY = mat("foot_bluegrey", (0.10, 0.16, 0.30), rough=0.5)
NAVY = mat("chelicera_navy", (0.012, 0.020, 0.055), rough=0.3, metal=0.5)
OLIVE = mat("belly_olive", (0.070, 0.055, 0.022))
SILVER = mat("hair_silver", (0.78, 0.82, 0.90))
GLINT = mat("eye_glint", (0.9, 0.95, 1.0), rough=0.2)
GLINT.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (0.55, 0.75, 1, 1)
GLINT.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.5


def link(obj):
    scene.collection.objects.link(obj)
    return obj


def obj_from_bm(name, bm, mats):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    return link(bpy.data.objects.new(name, me))


def blob(name, center, radii, mats, paint, sub=3, squash=None):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in bm.verts:
        p = v.co.copy()
        if squash:
            p = squash(p)
        v.co = Vector((p.x * radii[0], p.y * radii[1], p.z * radii[2]))
    bm.normal_update()
    for f in bm.faces:
        c = f.calc_center_median()
        f.material_index = paint(Vector((c.x / radii[0], c.y / radii[1], c.z / radii[2])))
    o = obj_from_bm(name, bm, mats)
    o.location = center
    return o


def fuzz(host, count, length, width, material, where=lambda n, p: True):
    """Short three-sided hairs standing off the surface of a mesh (one joined object, parented to the host)."""
    k = PALP_HAIR if host.name.startswith("palp") else HAIR
    count = int(round(count * k))
    width *= HAIR_WIDTH
    if count <= 0:
        return None
    me = host.data
    polys = list(me.polygons)
    areas = [p.area for p in polys]
    bm = bmesh.new()
    made = 0
    for p in random.choices(polys, weights=areas, k=count * 3):
        if made >= count:
            break
        vs = [me.vertices[i].co for i in p.vertices]
        a, b = random.random(), random.random()
        if a + b > 1:
            a, b = 1 - a, 1 - b
        pos = vs[0] + (vs[1] - vs[0]) * a + (vs[-1] - vs[0]) * b
        n = p.normal.copy()
        if not where(n, pos):
            continue
        t = n.orthogonal().normalized()
        u = n.cross(t)
        tip = pos + (n * .7 + Vector((random.uniform(-.5, .5), random.uniform(.1, .8), random.uniform(-.5, .5)))).normalized() * length * .78 * random.uniform(.6, 1.3)   # lies back along the body
        base = [bm.verts.new(pos + (t * math.cos(k * 2.094) + u * math.sin(k * 2.094)) * width) for k in range(3)]
        tv = bm.verts.new(tip)
        for k in range(3):
            bm.faces.new((base[k], base[(k + 1) % 3], tv))
        made += 1
    o = obj_from_bm(host.name + "_hair_" + material.name, bm, [material])
    o.parent = host
    return o


def segment(name, start, end, r0, r1, material, sides=6):
    """A tapered, slightly swollen limb piece. Origin at the start joint, local +Z along the limb."""
    d = end - start
    L = d.length
    bm = bmesh.new()
    rings = [(0.0, r0 * .78), (0.28, r0 * 1.08), (0.72, (r0 + r1) * .5), (1.0, r1 * .85)]
    loops = []
    for f, r in rings:
        loops.append([bm.verts.new((math.cos(k / sides * 6.28318) * r, math.sin(k / sides * 6.28318) * r, f * L)) for k in range(sides)])
    for a, b in zip(loops, loops[1:]):
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(list(reversed(loops[0])))
    bm.faces.new(loops[-1])
    bm.normal_update()
    o = obj_from_bm(name, bm, [material])
    o.location = start
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return o


def adopt(child, parent):
    bpy.context.view_layer.update()
    w = child.matrix_world.copy()
    child.parent = parent
    child.matrix_world = w


root = link(bpy.data.objects.new("JumpingSpider", None))


# ---------- cephalothorax: short, tall and square-faced ----------
def head_shape(p):
    q = Vector((math.copysign(abs(p.x) ** .72, p.x), math.copysign(abs(p.y) ** .75, p.y), math.copysign(abs(p.z) ** .78, p.z)))
    if q.y > 0:                      # narrows and drops towards the waist
        q.x *= 1 - .38 * q.y
        q.z *= 1 - .30 * q.y
    if q.z < 0:
        q.z *= .68                   # flat underneath
    return q


def head_paint(c):
    if c.y < -.62 and abs(c.x) < .74:
        if c.z > .70:
            return 4                 # thin cream brow above the eyes
        if c.z > -.30:
            return 3                 # the red face
    if c.z > .60 and -.62 <= c.y < .35 and abs(c.x) < .5:
        return 1
    if -.22 < c.z < .04 and c.y > -.45:
        return 2
    return 0


head = blob("cephalothorax", Vector((0, -.02, .60)), (.39, .45, .35), [BLACK, RUSSET, WHITE, RED, CREAM], head_paint, sub=4, squash=head_shape)
adopt(head, root)
fuzz(head, 520, .045, .0050, BLACK, lambda n, p: n.y > -.55)
fuzz(head, 120, .045, .0050, TAN, lambda n, p: n.z > .55 and n.y > -.4)
fuzz(head, 200, .050, .0045, WHITE, lambda n, p: -.14 < p.z < .0 and n.y > -.6)
fuzz(head, 900, .046, .0042, RED, lambda n, p: p.y < -.27 and -.10 < p.z < .245 and abs(p.x) < .29)
fuzz(head, 260, .050, .0042, CREAM, lambda n, p: p.y < -.18 and p.z >= .245)
fuzz(head, 70, .17, .0030, BLACK, lambda n, p: p.z > .19 and p.y < .10)     # long dark bristles on the crown
fuzz(head, 60, .12, .0028, SILVER, lambda n, p: abs(p.x) > .27 and p.z < .02)


# ---------- abdomen ----------
def abd_shape(p):
    q = p.copy()
    back = max(0, q.y)
    q.x *= 1 - .20 * back - .38 * back ** 2.4          # draws in to a soft point at the rear
    q.z *= 1 - .16 * back - .30 * back ** 2.4
    q.y *= 1 + .08 * back ** 3
    if q.y < 0:
        q.x *= 1 + .12 * q.y
    return q


def abd_paint(c):
    x, y, z = c
    if z > .35:
        if (x * x) / .06 + ((y - .05) ** 2) / .05 < 1:
            return 2                                   # central pale spot
        for sx in (-.38, .38):
            if ((x - sx) ** 2) / .03 + ((y - .45) ** 2) / .02 < 1:
                return 3                               # two orange spots
        if abs(x) < .12 and y > .5:
            return 3
        return 1 if abs(x) < .55 else 0
    if y < -.62 and z > -.25:
        return 2                                       # white band at the front of the abdomen
    return 0


abdomen = blob("abdomen", Vector((0, .82, .60)), (.33, .54, .30), [OLIVE, RUSSET, CREAM, ORANGE], abd_paint, sub=4, squash=abd_shape)
abdomen.rotation_euler = (math.radians(9), 0, 0)
adopt(abdomen, root)
fuzz(abdomen, 520, .055, .0052, BLACK, lambda n, p: n.z < .6)
fuzz(abdomen, 220, .075, .0035, SILVER, lambda n, p: n.z < .2)
fuzz(abdomen, 260, .050, .006, TAN, lambda n, p: n.z >= .5)
fuzz(abdomen, 90, .045, .006, WHITE, lambda n, p: n.y < -.55)

waist = segment("waist", Vector((0, .34, .57)), Vector((0, .40, .59)), .12, .12, BLACK, 8)
adopt(waist, root)
bpy.context.view_layer.update()
tip_y = max(v.co.y for v in abdomen.data.vertices)
for sx in (-1, 1):
    a = abdomen.matrix_world @ Vector((sx * .022, tip_y - .035, -.012))
    b = abdomen.matrix_world @ Vector((sx * .034, tip_y + .065, -.030))
    sp = segment("spinneret_%s" % ("L" if sx > 0 else "R"), a, b, .032, .011, BROWN)
    adopt(sp, abdomen)


# ---------- eyes ----------
def eye(name, pos, r, glint=True):
    o = blob(name, Vector(pos), (r, r * .85, r), [EYE], lambda c: 0, sub=3)
    for p in o.data.polygons:
        p.use_smooth = True
    adopt(o, head)
    if glint:
        g = blob(name + "_glint", Vector(pos) + Vector((-r * .35, -r * .80, r * .40)), (r * .17, r * .08, r * .17), [GLINT], lambda c: 0, sub=1)
        adopt(g, o)
    if glint:
        g2 = blob(name + "_sky", Vector(pos) + Vector((r * .02, -r * .82, r * .47)), (r * .46, r * .06, r * .17), [GLINT], lambda c: 0, sub=2)
        adopt(g2, o)


for sx, n in ((1, "L"), (-1, "R")):
    eye("eye_main_" + n, (sx * .122, -.450, .700), .124)          # the two big middle eyes
    eye("eye_side_" + n, (sx * .318, -.350, .722), .076)
    eye("eye_mid_" + n, (sx * .350, -.175, .800), .024, False)
    eye("eye_rear_" + n, (sx * .285, -.010, .905), .050)

# ---------- chelicerae and fangs ----------
for sx, n in ((1, "L"), (-1, "R")):
    c = segment("chelicera_" + n, Vector((sx * .095, -.355, .515)), Vector((sx * .105, -.455, .285)), .088, .060, NAVY, 8)
    adopt(c, head)
    f = segment("fang_" + n, Vector((sx * .105, -.455, .290)), Vector((sx * .030, -.465, .215)), .030, .004, BLACK)
    adopt(f, c)

# ---------- pedipalps: the two little "boxing gloves" ----------
for sx, n in ((1, "L"), (-1, "R")):
    pts = [Vector((sx * .230, -.330, .405)), Vector((sx * .245, -.575, .440)), Vector((sx * .195, -.690, .265)), Vector((sx * .155, -.690, .015))]
    parent = head
    for i, (a, b, r0, r1, m) in enumerate(((pts[0], pts[1], .086, .092, WHITE), (pts[1], pts[2], .118, .116, CREAM), (pts[2], pts[3], .112, .074, PALE))):
        s = segment("palp_%s_%d" % (n, i), a, b, r0, r1, m, 10)
        for q in s.data.polygons:
            q.use_smooth = len(q.vertices) == 4          # rounded, furry cushions
        adopt(s, parent)
        fuzz(s, (170, 340, 220)[i], .068, .0036, SILVER)
        fuzz(s, 40, .060, .0040, CREAM)
        parent = s

# ---------- eight legs: front pair heavy and long, the rest short and springy ----------
# joints for the right side: hip, trochanter, knee, shin end, ankle, toe
LEGS = [
    ("1", [(.26, -.22, .45), (.36, -.31, .45), (.47, -.54, .79), (.51, -.74, .54), (.47, -.85, .19), (.45, -.94, .03)], 1.16),
    ("2", [(.30, -.07, .44), (.45, -.10, .44), (.77, -.23, .70), (.91, -.34, .45), (.95, -.41, .17), (.98, -.47, .03)], 1.02),
    ("3", [(.29, .09, .44), (.43, .16, .44), (.73, .34, .70), (.88, .50, .44), (.93, .62, .17), (.96, .70, .03)], .98),
    ("4", [(.23, .23, .45), (.33, .37, .46), (.55, .63, .78), (.64, .89, .50), (.66, 1.07, .19), (.68, 1.20, .03)], 1.04),
]
RADII = [(.078, .078), (.082, .066), (.068, .056), (.052, .040), (.038, .026)]
JOINTS = {}
NAMES = ["coxa", "femur", "tibia", "metatarsus", "tarsus"]
for sx, n in ((1, "L"), (-1, "R")):
    for num, joints, thick in LEGS:
        pts = []
        for k, (x, y, z) in enumerate(joints):
            if k >= 2:
                x = joints[1][0] + (x - joints[1][0]) * LEG_IN     # drawn in towards the body
                y = joints[1][1] + (y - joints[1][1]) * (1 - (1 - LEG_IN) * .35)
            z += (LIFT, LIFT, LIFT * .7, LIFT * .35, 0, 0)[k] + HEAD_UP * (.95, .9, .55, .25, 0, 0)[k]
            pts.append(Vector((sx * x, y, z)))
        JOINTS["leg%s_%s" % (num, n)] = pts
        parent = root
        for i in range(5):
            m = [OLIVE, AMBER, RUSSET, AMBER, RUSSET][i]
            s = segment("leg%s_%s_%d_%s" % (num, n, i, NAMES[i]), pts[i], pts[i + 1], RADII[i][0] * thick, RADII[i][1] * thick, m, 8)
            adopt(s, parent)
            L = (pts[i + 1] - pts[i]).length
            if i > 0:
                fuzz(s, int(150 * L * thick), .040, .0062, PALE, lambda nn, p: abs(nn.x) > .35 and (p.z % .11) < .075)   # pale streaks lying on the leg
            fuzz(s, int(95 * L * thick), .070, .0032, SILVER)
            fuzz(s, int(24 * L), .150, .0022, SILVER)                                                                  # long fine hairs
            fuzz(s, int(14 * L), .120, .0028, BLACK)
            parent = s
        foot = segment("leg%s_%s_foot" % (num, n), pts[5], pts[5] + Vector((sx * .015, -.05 if num in "12" else .05, -.012)), .040 * thick, .022, BLUEGREY, 7)
        adopt(foot, parent)
        fuzz(foot, 70, .040, .0040, BLUEGREY)

for o in (head, abdomen, waist):
    o.location.z += LIFT
# the head is carried higher than the abdomen, with the face tipped up (eyes, fangs and feelers follow it)
head.location.z += HEAD_UP
head.rotation_euler.x = -math.radians(HEAD_TILT)
waist.location.z += HEAD_UP * .4

sternum = blob("sternum", Vector((0, .02, .45 + LIFT + HEAD_UP * .75)), (.27, .36, .13), [OLIVE], lambda c: 0, sub=3)
adopt(sternum, root)

# ---------- export ----------
bpy.context.view_layer.update()
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scene.objects if o.type == "MESH")
solid = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scene.objects if o.type == "MESH" and "_hair_" not in o.name)
print("TRIANGLES total=%d without_hair=%d objects=%d" % (tris, solid, len(scene.objects)))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "jumping_spider.blend"))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "jumping_spider.fbx"), object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_ALL")
bpy.ops.wm.obj_export(filepath=os.path.join(OUT, "jumping_spider.obj"))

exec(open(os.path.join(OUT, "export_game.py"), encoding="utf-8").read())

# ---------- previews ----------
ground = bpy.data.meshes.new("ground")
bm = bmesh.new()
bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=12)
bm.to_mesh(ground)
bm.free()
ground.materials.append(mat("ground", (0.20, 0.11, 0.07), rough=1))
link(bpy.data.objects.new("ground", ground))

world = bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.36, 0.28, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.75
for name, energy, rot in (("sun", 3.6, (48, -28, -25)), ("fill", 1.4, (65, 55, 40)), ("rim", 2.0, (-55, 10, 0))):
    l = bpy.data.lights.new(name, "SUN")
    l.energy = energy
    l.angle = math.radians(12)
    o = link(bpy.data.objects.new(name, l))
    o.rotation_euler = tuple(math.radians(a) for a in rot)

cam = bpy.data.cameras.new("cam")
cam.lens = 70
co = link(bpy.data.objects.new("cam", cam))
scene.camera = co
scene.render.resolution_x = 1280
scene.render.resolution_y = 900
for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass

VIEWS = {
    "front": ((0.0, -5.4, 1.25), (0, -.1, .52)),
    "three_quarter": ((4.4, -4.9, 2.8), (0, .06, .42)),
    "side": ((6.8, .22, 1.2), (0, .22, .50)),
    "top": ((0.0, .12, 7.8), (0, .17, .4)),
    "face": ((0.55, -2.55, .95), (0, -.35, .52)),
}
for vname, (pos, look) in VIEWS.items():
    co.location = Vector(pos)
    co.rotation_euler = (Vector(look) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUT, "preview_" + vname + ".png")
    bpy.ops.render.render(write_still=True)
bpy.data.objects["ground"].data.materials[0] = mat("leaf", (0.10, 0.36, 0.012), rough=0.7)
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.012, 0.13, 0.008, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0
cam.lens = 78
cam.dof.use_dof = True
cam.dof.focus_distance = (Vector((0, -.55, .62)) - Vector((0, -5.6, .95))).length
cam.dof.aperture_fstop = 0.35
co.location = Vector((0, -5.6, .95))
co.rotation_euler = (Vector((0, -.2, .68)) - co.location).to_track_quat("-Z", "Y").to_euler()
fill = link(bpy.data.objects.new("front_fill", bpy.data.lights.new("front_fill", "SUN")))
fill.data.energy = 1.6
fill.rotation_euler = (math.radians(72), 0, math.radians(-8))
scene.render.filepath = os.path.join(OUT, "preview_reference_match.png")
bpy.ops.render.render(write_still=True)
print("DONE")
