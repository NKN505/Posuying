# Genera los tapones de munon para el desmembramiento y los exporta a Unity.
#
# Uso (sin abrir Blender):
#   blender --background --python FuentesArte/Gore/crear_munones.py
#
# Crea dos objetos en FuentesArte/Gore/Munones.blend y los exporta juntos a
# Assets/_Posuying/Arte/Gore/Munones.fbx:
#   - Munon_Limpio:     corte de machete. Solo el hueso con tuetano: la carne la hace
#                       el juego a medida del agujero (Desmembrable.cs).
#   - Munon_Desgarrado: reventado (escopeta, mas adelante). Borde irregular,
#                       carne abultada y una astilla de hueso.
#
# Medidas: diametro 1 m, para escalarlo en Unity al grosor del miembro.
# La cara de carne mira a +Z en Blender, que en Unity es +Y. La "falda"
# baja un poco por debajo del borde para tapar el filo de la piel.
# Se puede retocar a mano en el .blend y volver a exportar con File > Export.
import bpy, bmesh, math, os, random
from mathutils import Vector, noise

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.abspath(os.path.join(AQUI, "..", ".."))
FBX = os.path.join(RAIZ, "Assets", "_Posuying", "Arte", "Gore", "Munones.fbx")
BLEND = os.path.join(AQUI, "Munones.blend")

bpy.ops.wm.read_factory_settings(use_empty=True)


def material(nombre, color, rugosidad):
    m = bpy.data.materials.new(nombre)
    try:
        m.use_nodes = True
    except Exception:
        pass
    bsdf = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = rugosidad
    m.diffuse_color = (*color, 1.0)
    return m


CARNE = material("Gore_Carne", (0.32, 0.02, 0.02), 0.35)
HUESO = material("Gore_Hueso", (0.85, 0.80, 0.68), 0.6)
TUETANO = material("Gore_Tuetano", (0.25, 0.06, 0.03), 0.5)


def munon(nombre, irregular, bultos, astilla, semilla, solo_hueso=False):
    random.seed(semilla)
    malla = bpy.data.meshes.new(nombre)
    obj = bpy.data.objects.new(nombre, malla)
    bpy.context.collection.objects.link(obj)
    for m in (CARNE, HUESO, TUETANO):
        obj.data.materials.append(m)

    bm = bmesh.new()
    seg, anillos = 40, 9
    r_hueso, r_tuet = 0.15, 0.065
    off = Vector((semilla * 3.1, 0.0, 0.0))

    def radio_borde(a):
        # Borde: circulo perfecto o desgarrado
        n = noise.noise(Vector((math.cos(a) * 2.0, math.sin(a) * 2.0, 0.0)) + off)
        dientes = (random.random() - 0.5) * 0.6 * irregular
        return 0.5 * (1.0 + irregular * 0.22 * n + dientes * 0.12)

    bordes = [radio_borde(2 * math.pi * i / seg) for i in range(seg)]

    def altura(x, y, t):
        # t: 0 junto al hueso, 1 en el borde. Cupula suave + bultos de carne.
        cupula = 0.05 * (1.0 - t * t)
        b = noise.noise(Vector((x * 7.0, y * 7.0, 0.0)) + off) * bultos
        return cupula + b * (1.0 - 0.6 * t)

    # Anillos de carne desde el hueso hasta el borde
    filas = []
    for k in range(anillos + 1):
        t = k / anillos
        fila = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            r = r_hueso + (bordes[i] - r_hueso) * t
            x, y = math.cos(a) * r, math.sin(a) * r
            fila.append(bm.verts.new((x, y, altura(x, y, t))))
        filas.append(fila)
    for k in range(anillos):
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((filas[k][i], filas[k][j], filas[k + 1][j], filas[k + 1][i]))
            f.material_index = 0
            f.smooth = True

    # Falda hacia abajo: tapa el filo de la piel del miembro
    falda = []
    for i in range(seg):
        v = filas[-1][i].co
        falda.append(bm.verts.new((v.x * 0.97, v.y * 0.97, -0.14 - random.random() * 0.04 * irregular)))
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((filas[-1][i], filas[-1][j], falda[j], falda[i]))
        f.material_index = 0
        f.smooth = True

    # Hueso: tubo desde la carne hacia arriba, con tuetano dentro
    alto = 0.07 + astilla
    arriba, dentro = [], []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        # La astilla: el hueso no se corta recto, sube mas por un lado
        z = alto - (astilla * (0.5 + 0.5 * math.cos(a))) + random.random() * 0.01 * (1 + irregular * 4)
        arriba.append(bm.verts.new((math.cos(a) * r_hueso * 0.98, math.sin(a) * r_hueso * 0.98, z)))
        dentro.append(bm.verts.new((math.cos(a) * r_tuet, math.sin(a) * r_tuet, z - 0.012)))
    for i in range(seg):
        j = (i + 1) % seg
        lateral = bm.faces.new((filas[0][i], filas[0][j], arriba[j], arriba[i]))
        lateral.material_index = 1
        corona = bm.faces.new((arriba[i], arriba[j], dentro[j], dentro[i]))
        corona.material_index = 1
    centro = bm.verts.new((0.0, 0.0, min(v.co.z for v in dentro) - 0.02))
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((dentro[i], dentro[j], centro))
        f.material_index = 2
        f.smooth = True

    if solo_hueso:
        for v in filas[0]:
            v.co.z = -0.2   # que no se vea el final del tubo aunque la carne se hunda
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index == 0], context='FACES')
        # Asoma algo mas, con el corte sin alisar
        for v in arriba + dentro + [centro]:
            v.co.z += 0.10

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(malla)
    bm.free()

    # Las normales tienen que mirar hacia fuera (+Z); si recalc se equivoca
    # en la tapa, se dan la vuelta todas.
    if sum(p.normal.z * p.area for p in malla.polygons if p.material_index != 1 or not solo_hueso) < 0:
        for p in malla.polygons:
            p.flip()

    # UV plana desde arriba: el material ahora es un color, pero asi se le
    # puede poner textura sin tocar la malla
    uv = malla.uv_layers.new(name="UVMap")
    for p in malla.polygons:
        for li in p.loop_indices:
            co = malla.vertices[malla.loops[li].vertex_index].co
            uv.data[li].uv = (co.x + 0.5, co.y + 0.5)
    return obj


limpio = munon("Munon_Limpio", irregular=0.0, bultos=0.012, astilla=0.0, semilla=1, solo_hueso=True)
desgarrado = munon("Munon_Desgarrado", irregular=1.0, bultos=0.05, astilla=0.12, semilla=2)
desgarrado.location.x = 1.5   # solo para verlos separados en el .blend
bpy.context.view_layer.update()

os.makedirs(os.path.dirname(FBX), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=BLEND)

# Al exportar, cada uno en el origen
desgarrado.location.x = 0.0
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=False, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False,
                         bake_space_transform=True)
print("OK", FBX)
