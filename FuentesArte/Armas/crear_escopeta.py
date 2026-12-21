"""Prepara la recortada de dos canones para Unity.

Modelo: "Double Barrel Shotgun", de Jean PFP, CC0 (dominio publico)
https://opengameart.org/content/double-barrel-shotgun

  blender --background --factory-startup --disable-autoexec --python crear_escopeta.py

Que hace: escala real (55 cm), origen en la empunadura, canones aparte con el
giro en la bisagra (para abrirla al recargar), dos cartuchos y una textura con
el color y, en el alfa, el brillo (1 - rugosidad), que es como lo lee URP.
"""
import bpy, math, os
import numpy as np
from mathutils import Matrix, Vector

AQUI = os.path.dirname(os.path.abspath(__file__))
ORIG = os.path.join(AQUI, "Escopeta_original")
SAL = os.path.normpath(os.path.join(AQUI, "..", "..", "Assets", "_Posuying", "Arte", "Armas", "Escopeta"))

bpy.ops.wm.open_mainfile(filepath=os.path.join(ORIG, "doubleBarrelLow.blend"), use_scripts=False)
for o in list(bpy.data.objects):
    if o.type != 'MESH':
        bpy.data.objects.remove(o)

E = 0.55 / 4.528                                # el original mide 4,528 de punta a punta
GATILLO = Vector((-1.18, 0.110, -0.32))         # en el original: canon hacia +X, arriba +Z
BISAGRA = Vector((-0.013, 0.107, -0.001))
# Origen donde lo tiene la pistola respecto a su gatillo: asi cae en la misma mano
ORIGEN = GATILLO + Vector((-0.059, 0, -0.065)) / E
GIRO = Matrix.Rotation(math.radians(90), 4, 'Z')    # canon a +Y: en Unity sale hacia +Z

def a_unity(p):
    return GIRO @ ((Vector(p) - ORIGEN) * E)

M = GIRO @ Matrix.Scale(E, 4) @ Matrix.Translation(-ORIGEN)
nombres = {"Circle.004": "Cuerpo", "Cylinder": "Canones", "Cylinder.007": "Gatillos"}
obj = {}
for viejo, nuevo in nombres.items():
    o = bpy.data.objects[viejo]
    o.data.transform(M @ o.matrix_world)
    o.matrix_world = Matrix.Identity(4)
    o.name = o.data.name = nuevo
    obj[nuevo] = o

# Los canones giran por la bisagra
b = a_unity(BISAGRA)
obj["Canones"].data.transform(Matrix.Translation(-b))
obj["Canones"].location = b

# Materiales con nombre propio (Unity los sustituye por los suyos)
for m in bpy.data.materials:
    if m.name.strip() == "Metal": m.name = "Escopeta_Metal"
    elif m.name.strip() == "Wood": m.name = "Escopeta_Madera"
laton = bpy.data.materials.new("Escopeta_Laton")
rojo = bpy.data.materials.new("Escopeta_Cartucho")

# Dos cartuchos asomando en la recamara, hijos de los canones
for i, lado in enumerate((-1, 1)):
    culata = a_unity((-0.664, 0.107 + lado * 0.104, 0.268)) - b
    bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.0092, depth=0.012, location=(0, 0, 0))
    base = bpy.context.object
    base.data.materials.append(laton)
    base.data.transform(Matrix.Translation(culata + Vector((0, 0.004, 0))) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.0085, depth=0.045, location=(0, 0, 0))
    tubo = bpy.context.object
    tubo.data.materials.append(rojo)
    tubo.data.transform(Matrix.Translation(culata + Vector((0, 0.032, 0))) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    bpy.ops.object.select_all(action='DESELECT')
    tubo.select_set(True); base.select_set(True)
    bpy.context.view_layer.objects.active = base
    bpy.ops.object.join()
    base.name = base.data.name = "Cartucho_%d" % (i + 1)
    base.parent = obj["Canones"]

for nombre, p in (("Boca", (1.86, 0.107, 0.268)), ):
    e = bpy.data.objects.new(nombre, None)
    e.location = a_unity(p) - b
    e.parent = obj["Canones"]
    bpy.context.scene.collection.objects.link(e)

# --- Textura: color + brillo en el alfa, oclusion mezclada en el color ---
def leer(n):
    im = bpy.data.images.load(os.path.join(ORIG, n))
    im.colorspace_settings.name = 'Non-Color'
    w, h = im.size
    return np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
D, R, AO = leer("doubleBarrelD.png"), leer("doubleBarrelR.png"), leer("doubleBarrelAO.png")
def a_tam(x, h, w):
    return x[(np.arange(h) * x.shape[0] // h)][:, (np.arange(w) * x.shape[1] // w)]
h, w = D.shape[:2]
R, AO = a_tam(R, h, w), a_tam(AO, h, w)
sale = D.copy()
sale[..., :3] *= 0.35 + 0.65 * AO[..., :1]
sale[..., 3] = np.clip(1 - R[..., 0], 0.05, 0.95)
im = bpy.data.images.new("Escopeta_Color", w, h, alpha=True)
im.colorspace_settings.name = 'Non-Color'
im.alpha_mode = 'STRAIGHT'
im.pixels = sale.ravel()
im.filepath_raw = os.path.join(SAL, "Escopeta_Color.png")
im.file_format = 'PNG'
im.save()
print("TEX", w, h, "rug media", R[..., 0].mean())

bpy.ops.export_scene.fbx(filepath=os.path.join(SAL, "Escopeta.fbx"), apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', add_leaf_bones=False, bake_space_transform=True,
                         object_types={'MESH', 'EMPTY'})
for o in bpy.data.objects: print("OBJ", o.name, o.parent and o.parent.name, [round(v, 4) for v in o.matrix_world.translation], [round(v, 3) for v in o.dimensions])
print("OK")
