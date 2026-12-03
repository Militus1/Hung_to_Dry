# Rebuilds the spider ONLY from assets\jumper_spider.obj + jumper_parts.txt, reading them the way the mod's OBJ reader does
# (mirror X, reverse winding), checks it, and renders it.
import bpy, bmesh, math, os
from mathutils import Vector
OUT = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.normpath(os.path.join(OUT, "..", "..", "assets"))
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene
joints, ends, parents, mats = {}, {}, {}, {}
for line in open(os.path.join(GAME, "jumper_parts.txt")):
    w = line.split()
    if not w or w[0] == "#": continue
    if w[0] == "part":
        parents[w[1]] = w[2]; joints[w[1]] = Vector(tuple(map(float, w[3:6])))
        if len(w) > 6: ends[w[1]] = Vector(tuple(map(float, w[6:9])))
    else:
        m = bpy.data.materials.new(w[1]); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"].inputs
        lin = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
        col = (lin(float(w[2])), lin(float(w[3])), lin(float(w[4])), 1)
        b["Base Color"].default_value = col; b["Roughness"].default_value = 1 - float(w[5]); b["Metallic"].default_value = float(w[6])
        if float(w[7]) > 0: b["Emission Color"].default_value = col; b["Emission Strength"].default_value = float(w[7])
        mats[w[1]] = m
V, N, parts, cur, mat = [], [], {}, None, None
for line in open(os.path.join(GAME, "jumper_spider.obj")):
    w = line.split()
    if not w or w[0] == "#": continue
    if w[0] == "v": V.append(Vector((-float(w[1]), float(w[2]), float(w[3]))))       # Unity axes
    elif w[0] == "vn": N.append(Vector((-float(w[1]), float(w[2]), float(w[3]))))
    elif w[0] == "o": cur = parts.setdefault(w[1], [])
    elif w[0] == "usemtl": mat = w[1]
    elif w[0] == "f":
        ids = [tuple(int(x) - 1 for x in t.split("//")) for t in w[1:]]
        for k in range(1, len(ids) - 1): cur.append((mat, ids[0], ids[k + 1], ids[k]))
def back(u): return Vector((-u.x, -u.z, u.y))          # Unity -> Blender
agree = total = 0
low = 9.0
for name, tris in parts.items():
    names = sorted({t[0] for t in tris}); bm = bmesh.new()
    for t in tris:
        pu = [V[i[0]] + joints[name] for i in t[1:]]
        low = min(low, min(p.y for p in pu))
        # Unity is left-handed: a front face is clockwise, its normal is (b-a)x(c-a) there too
        gn = (pu[1] - pu[0]).cross(pu[2] - pu[0]); sn = N[t[1][1]] + N[t[2][1]] + N[t[3][1]]
        if gn.length > 1e-9: total += 1; agree += gn.dot(sn) > 0
        vs = [bm.verts.new(back(p)) for p in (pu[0], pu[1], pu[2])]
        f = bm.faces.new(vs); f.material_index = names.index(t[0])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for n in names: me.materials.append(mats[n])
    scene.collection.objects.link(bpy.data.objects.new(name, me))
allp = [V[i[0]] + joints[n] for n, ts in parts.items() for t in ts for i in t[1:]]
size = [max(p[a] for p in allp) - min(p[a] for p in allp) for a in range(3)]
print("CHECK parts=%d/%d triangles=%d facing_ok=%.1f%%" % (len(parts), len(joints), sum(map(len, parts.values())), 100.0 * agree / total))
print("CHECK size (Unity) width=%.2f height=%.2f length=%.2f lowest_y=%.3f" % (size[0], size[1], size[2], low))
print("CHECK left legs x<0:", all(joints[n].x < 0 for n in joints if n.startswith("leg") and "_L_" in n), " right legs x>0:", all(joints[n].x > 0 for n in joints if n.startswith("leg") and "_R_" in n))
print("CHECK front legs forward of back legs:", joints["leg1_L_shin"].z > joints["leg4_L_shin"].z, " head forward of abdomen:", joints["body"].z > joints["abdomen"].z)
print("CHECK toe heights:", " ".join("%s=%.2f" % (n[:6], ends[n].y) for n in sorted(ends) if n.endswith("shin")))
world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (.42, .36, .28, 1)
for e, r in ((3.6, (48, -28, -25)), (1.6, (65, 55, 40)), (2.0, (-55, 10, 0))):
    o = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); o.data.energy = e; o.rotation_euler = tuple(map(math.radians, r)); scene.collection.objects.link(o)
cam = bpy.data.cameras.new("c"); cam.lens = 70; co = bpy.data.objects.new("c", cam); scene.collection.objects.link(co); scene.camera = co
co.location = Vector((4.4, -4.9, 2.8)); co.rotation_euler = (Vector((0, .12, .55)) - co.location).to_track_quat("-Z", "Y").to_euler()
scene.render.resolution_x, scene.render.resolution_y = 1280, 900
scene.render.filepath = os.path.join(OUT, "preview_game_export.png")
bpy.ops.render.render(write_still=True)
