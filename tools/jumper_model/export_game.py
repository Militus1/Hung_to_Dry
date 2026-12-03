# Run from make_jumper.py: writes the model as the mod will read it.
#   assets\jumper_spider.obj   one "o" per moving part, vertices relative to the part's joint, one "usemtl" run per material
#   assets\jumper_parts.txt    the parts (parent, joint position, leg end) and the materials
# Positions are in the OBJ's usual axes (x, z, -y); the mod's reader mirrors X, which gives Unity's (+X = the spider's right, +Z = forward).
GAME = os.path.normpath(os.path.join(OUT, "..", "..", "assets"))
os.makedirs(GAME, exist_ok=True)
bpy.context.view_layer.update()
by = {o.name: o for o in scene.objects}


def collect(top, stop):
    out = [top]
    for c in top.children:
        if c not in stop:
            out += collect(c, stop)
    return out


roots = {by["chelicera_L"], by["chelicera_R"], by["palp_L_0"], by["palp_R_0"]}
ab_front = abdomen.matrix_world @ Vector((0, min(v.co.y for v in abdomen.data.vertices) + .06, 0))
parts = []          # (name, parent, joint, end or None, objects)
body_objs = collect(head, roots) + collect(waist, set()) + collect(sternum, set())
parts.append(("body", "-", head.matrix_world.translation.copy(), None, body_objs))
parts.append(("abdomen", "body", ab_front, None, collect(abdomen, set())))
for n in ("L", "R"):
    parts.append(("chelicera_" + n, "body", by["chelicera_" + n].matrix_world.translation.copy(), None, collect(by["chelicera_" + n], set())))
    parts.append(("palp_" + n, "body", by["palp_%s_0" % n].matrix_world.translation.copy(), None, collect(by["palp_%s_0" % n], set())))
for key in sorted(JOINTS):
    pts = JOINTS[key]
    s0, s1, s2 = (by["%s_%d_%s" % (key, i, NAMES[i])] for i in (0, 1, 2))
    parts.append((key + "_coxa", "body", pts[0], pts[1], collect(s0, {s1})))
    parts.append((key + "_femur", key + "_coxa", pts[1], pts[2], collect(s1, {s2})))
    parts.append((key + "_shin", key + "_femur", pts[2], pts[5], collect(s2, set())))   # everything below the knee, foot included


SMOOTH_COS = math.cos(math.radians(66))


def conv(v):
    return (v.x, v.z, -v.y)


obj, vcount, ncount, tris = [], 0, 0, {}
used = {}
for name, parent, joint, end, objs in parts:
    faces = {}
    verts, norms = [], []
    nindex = {}
    for o in objs:
        if o.type != "MESH":
            continue
        me = o.data
        M = o.matrix_world
        N = M.to_3x3().inverted_safe().transposed()
        base = len(verts)
        verts += [conv(M @ v.co - joint) for v in me.vertices]
        # The game draws a dark line wherever the surface direction jumps, so flat facets showed every triangle. Corners now share a
        # direction with the neighbouring faces that meet them at less than SMOOTH_ANGLE; only real creases (segment ends) keep a line.
        # Hairs stay faceted (they are single slivers).
        hair_obj = "_hair_" in o.name or "_lash" in o.name
        fn = [(N @ p.normal).normalized() for p in me.polygons]
        touching = {}
        for p in me.polygons:
            for i in p.vertices:
                touching.setdefault(i, []).append(p.index)
        for p in me.polygons:
            m = me.materials[p.material_index]
            used[m.name] = m
            ids = []
            for i in p.vertices:
                if hair_obj:
                    nn = fn[p.index]
                else:
                    nn = Vector((0, 0, 0))
                    for q in touching[i]:
                        if fn[q].dot(fn[p.index]) >= SMOOTH_COS:
                            nn += fn[q] * max(me.polygons[q].area, 1e-9)
                    nn = nn.normalized() if nn.length > 1e-12 else fn[p.index]
                key = tuple(round(c, 3) for c in conv(nn))
                if key not in nindex:
                    nindex[key] = len(norms)
                    norms.append(key)
                ids.append((base + i, nindex[key]))
            faces.setdefault(m.name, []).append(ids)
    obj.append("o " + name)
    obj += ["v %.5f %.5f %.5f" % v for v in verts]
    obj += ["vn %.4f %.4f %.4f" % n for n in norms]
    t = 0
    for mname, fl in faces.items():
        obj.append("usemtl " + mname)
        for f in fl:
            obj.append("f " + " ".join("%d//%d" % (vcount + a + 1, ncount + b + 1) for a, b in f))
            t += len(f) - 2
    tris[name] = t
    vcount += len(verts)
    ncount += len(norms)


def srgb(c):
    return 12.92 * c if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


def unity(v):
    return "%.5f %.5f %.5f" % (-v.x, v.z, -v.y)


txt = ["# Hung to Dry jumping spider. part <name> <parent> <joint x y z> [<leg end x y z>]   (Unity axes, model units, ground at y = 0)"]
for name, parent, joint, end, objs in parts:
    txt.append("part %s %s %s%s" % (name, parent, unity(joint), (" " + unity(end)) if end is not None else ""))
txt.append("# material <name> <r g b (sRGB)> <smoothness> <metallic> <glow>")
for mname, m in sorted(used.items()):
    b = m.node_tree.nodes["Principled BSDF"].inputs
    col = b["Base Color"].default_value
    glow = b["Emission Strength"].default_value if "Emission Strength" in b else 0.0
    txt.append("material %s %.4f %.4f %.4f %.2f %.2f %.2f" % (mname, srgb(col[0]), srgb(col[1]), srgb(col[2]), 1 - b["Roughness"].default_value, b["Metallic"].default_value, glow))
open(os.path.join(GAME, "jumper_spider.obj"), "w", newline="\n").write("# Hung to Dry jumping spider, parts relative to their joints\n" + "\n".join(obj) + "\n")
open(os.path.join(GAME, "jumper_parts.txt"), "w", newline="\n").write("\n".join(txt) + "\n")
hair = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scene.objects if o.type == "MESH" and "_hair_" in o.name)
print("GAME parts=%d materials=%d triangles=%d (hair %d) vertices=%d" % (len(parts), len(used), sum(tris.values()), hair, vcount))
