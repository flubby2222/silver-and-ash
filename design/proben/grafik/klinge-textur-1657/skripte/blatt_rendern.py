"""Ein Blatt aus Modellen und Ansichten: gleiche Kamera, gleiches Licht, gleicher Massstab, Textur ungefiltert, Farben unverfaelscht.

  blender --background --python blatt_rendern.py -- out.png --modelle a.glb,b.glb --ansichten oben,seite,unten,schraeg
          [--breite 0.56] [--hoehe 0.24] [--px 1000]      (Meter je Kachel, Bildpunkte je Meter)
Zeilen = Modelle (modell.glb@sicht setzt die Ansicht dieser Zeile fest), Spalten = Ansichten. Ansichten: oben (Breitseite), seite, unten (Rueckseite), schraeg, vorn (auf die Spitze), hinten (Knauf).
Licht je Dreieck: 0.70 + 0.30 * Lambert, also wie im Spiel flach und ohne Glanzpunkt. Teile flash* bleiben weg."""
import argparse, math, sys
import bpy
from mathutils import Matrix, Vector

a = argparse.ArgumentParser(); a.add_argument("out"); a.add_argument("--modelle", required=True); a.add_argument("--ansichten", default="oben,seite,unten,schraeg")
a.add_argument("--breite", type=float, default=0.56); a.add_argument("--hoehe", type=float, default=0.24); a.add_argument("--px", type=float, default=1000)
A = a.parse_args(sys.argv[sys.argv.index("--") + 1:])
R = lambda g, x: Matrix.Rotation(math.radians(g), 4, x)
# Blender-Achsen nach dem Import: x quer, -y zur Spitze, z oben; das Blatt liegt in der xy-Ebene, Blick von +z, Spitze nach rechts
OBEN = R(90, "Z")
SICHT = {"oben": OBEN, "seite": R(-90, "X") @ OBEN, "unten": R(180, "X") @ OBEN, "schraeg": R(-22, "Z") @ R(-40, "X") @ OBEN,
         "vorn": R(-90, "X"), "hinten": R(-90, "X") @ R(180, "Z")}
bpy.ops.wm.read_factory_settings(use_empty=True)
licht = Vector((-0.45, 0.65, 0.62)).normalized(); mod, ans = A.modelle.split(","), A.ansichten.split(",")
for i, m in enumerate(mod):
    m, _, fest = m.partition("@")
    vor = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=m); neu = [o for o in bpy.data.objects if o not in vor]
    teile = [o for o in neu if o.type == "MESH" and not o.name.lower().startswith("flash")]
    for mat in {s.material for o in teile for s in o.material_slots}:
        n = mat.node_tree.nodes; img = next(k.image for k in n if k.type == "TEX_IMAGE"); n.clear()
        t, c, x, e, o = [n.new("ShaderNode" + k) for k in ("TexImage", "Attribute", "VectorMath", "Emission", "OutputMaterial")]
        t.image, t.interpolation, c.attribute_name, x.operation = img, "Closest", "licht", "MULTIPLY"; l = mat.node_tree.links
        l.new(t.outputs[0], x.inputs[0]); l.new(c.outputs[0], x.inputs[1]); l.new(x.outputs[0], e.inputs[0]); l.new(e.outputs[0], o.inputs[0])
    for j, s in enumerate([fest] * len(ans) if fest else ans):
        kopien = []
        for o in teile:
            me = o.data.copy(); me.transform(SICHT[s] @ o.matrix_world); me.update()
            f = me.attributes.new("licht", "FLOAT_COLOR", "FACE")
            for p in me.polygons: h = (0.70 + 0.30 * max(0, p.normal.dot(licht))) ** 2.2; f.data[p.index].color = (h, h, h, 1)
            kopien.append(me)
        P = [v.co for me in kopien for v in me.vertices]; mitte = [(min(p[k] for p in P) + max(p[k] for p in P)) / 2 for k in range(3)]
        for me in kopien:
            k = bpy.data.objects.new("k", me); k.location = (j * A.breite - mitte[0], -i * A.hoehe - mitte[1], -mitte[2]); bpy.context.collection.objects.link(k)
    for o in neu: bpy.data.objects.remove(o)
S = bpy.context.scene; W, H = A.breite * len(ans), A.hoehe * len(mod)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); S.collection.objects.link(cam); S.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = max(W, H); cam.location = (W / 2 - A.breite / 2, -H / 2 + A.hoehe / 2, 3)
S.world = bpy.data.worlds.new("w"); S.world.color = (0.020, 0.018, 0.024)
S.render.engine = "BLENDER_EEVEE"; S.eevee.taa_render_samples = 1; S.render.filter_size = 0.0; S.view_settings.view_transform = "Standard"
S.render.resolution_x, S.render.resolution_y = round(W * A.px), round(H * A.px); S.render.filepath = A.out; S.render.image_settings.file_format = "PNG"
bpy.ops.render.render(write_still=True); print("BLATT", A.out, S.render.resolution_x, S.render.resolution_y)
