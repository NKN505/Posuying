# Genera el machete que se ve al golpear y lo exporta a Unity.
#
# Uso (sin abrir Blender):
#   blender --background --python FuentesArte/Gore/crear_machete.py
#
# En metros. El puno esta en el origen, la hoja sube por +Z (en Unity, +Y) y el
# filo mira a +X. Materiales: Machete_Hoja, Machete_Filo, Machete_Mango.
import bpy, bmesh, os

AQUI = os.path.dirname(os.path.abspath(__file__))
FBX = os.path.abspath(os.path.join(AQUI, "..", "..", "Assets", "_Posuying", "Arte", "Gore", "Machete.fbx"))
bpy.ops.wm.read_factory_settings(use_empty=True)

malla = bpy.data.meshes.new("Machete")
obj = bpy.data.objects.new("Machete", malla)
bpy.context.collection.objects.link(obj)
for n, c in (("Machete_Hoja", (.25, .25, .26, 1)), ("Machete_Filo", (.7, .7, .72, 1)), ("Machete_Mango", (.05, .04, .03, 1))):
    m = bpy.data.materials.new(n)
    m.diffuse_color = c
    malla.materials.append(m)

bm = bmesh.new()

# Hoja: secciones (altura, x del lomo, x donde empieza el bisel, x del filo)
SEC = [(0.07, -0.018, 0.010, 0.018), (0.10, -0.019, 0.012, 0.024), (0.22, -0.020, 0.016, 0.030),
       (0.36, -0.021, 0.024, 0.040), (0.45, -0.020, 0.028, 0.045), (0.50, -0.012, 0.024, 0.038),
       (0.535, 0.004, 0.014, 0.020)]
G = 0.0016  # medio grosor
filas = [[bm.verts.new(p) for p in ((l, -G, z), (b, -G, z), (f, 0, z), (b, G, z), (l, G, z))] for z, l, b, f in SEC]
for a, b in zip(filas, filas[1:]):
    for i in range(5):
        j = (i + 1) % 5
        bm.faces.new((a[i], a[j], b[j], b[i])).material_index = 1 if i in (1, 2) else 0
bm.faces.new(filas[0][::-1])
bm.faces.new(filas[-1]).material_index = 1

# Mango: secciones ovaladas con un poco de curva y tope abajo
import math
MAN = [(-0.065, 0.004, 0.019, 0.013), (-0.055, 0.003, 0.021, 0.014), (-0.035, 0.0, 0.016, 0.011),
       (0.0, -0.002, 0.018, 0.012), (0.045, 0.0, 0.016, 0.011), (0.075, 0.0, 0.021, 0.013), (0.082, 0.0, 0.019, 0.011)]
N = 12
an = [[bm.verts.new((cx + math.cos(2 * math.pi * i / N) * rx, math.sin(2 * math.pi * i / N) * ry, z)) for i in range(N)]
      for z, cx, rx, ry in MAN]
for a, b in zip(an, an[1:]):
    for i in range(N):
        j = (i + 1) % N
        f = bm.faces.new((a[i], a[j], b[j], b[i]))
        f.material_index = 2
        f.smooth = True
bm.faces.new(an[0][::-1]).material_index = 2
bm.faces.new(an[-1]).material_index = 2

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(malla)
bm.free()

bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(AQUI, "Machete.blend"))
bpy.ops.export_scene.fbx(filepath=FBX, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False,
                         bake_space_transform=True)
print("OK", FBX)
