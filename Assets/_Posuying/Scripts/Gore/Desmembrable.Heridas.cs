using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Las heridas de bala: marcas en la piel antes de perder el miembro.
//
// COMO FUNCIONA
// Quien dispara cruza cada bala con la malla del enemigo en la pose de este
// fotograma (Tocar): sabe el punto exacto de la piel, el hueso que la mueve y que
// miembro es. Se manda a todos pegado al hueso (HeridaRed) y cada maquina copia
// los triangulos de piel de alrededor en una malla fina encima, con la textura de
// la herida proyectada y los mismos pesos: sigue al cuerpo sin tocar el material
// del enemigo, sea cual sea.
//
// POR CAPAS
// El primer balazo abre un agujero en la carne. Si otro cae casi en el mismo
// sitio, se hace una herida grande en la que asoma el hueso.
//
// Solo se ven con la sangre en "Alta" (Opciones > General).
public partial class Desmembrable
{
    /// <summary>Una herida que viaja por la red: pegada a un hueso.</summary>
    public struct HeridaRed : INetworkSerializable
    {
        public byte piel;           // indice en _pieles
        public ushort hueso;        // indice en sus huesos
        public Vector3 local;       // punto, en el espacio del hueso
        public Vector3 dir;         // hacia donde iba la bala, en el espacio del hueso

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref piel);
            s.SerializeValue(ref hueso);
            s.SerializeValue(ref local);
            s.SerializeValue(ref dir);
        }
    }

    public struct Toque
    {
        public int pieza;           // miembro alcanzado, -1 el tronco
        public Vector3 punto;
        public HeridaRed herida;
    }

    private class Herida
    {
        public Transform hueso;
        public Vector3 local, dir;
        public int nivel;
        public readonly List<Capa> capas = new List<Capa>();    // una por cada piel que toca
    }

    private class Capa
    {
        public SkinnedMeshRenderer piel, copia;
        public Mesh malla;
        public List<int> vertices;      // de la piel, tres por triangulo
        public List<Vector2> uv;
    }

    // Datos de la malla que Unity copia entera cada vez que se piden
    private class Datos { public Vector3[] pos, nor; public BoneWeight[] pesos; public Matrix4x4[] bind; }
    private static readonly Dictionary<Mesh, Datos> DatosCache = new Dictionary<Mesh, Datos>();

    private readonly List<Herida> _heridas = new List<Herida>();

    private static Datos DatosDe(Mesh m)
    {
        if (DatosCache.TryGetValue(m, out var d)) return d;
        d = new Datos { pos = m.vertices, nor = m.normals, pesos = m.boneWeights, bind = m.bindposes };
        DatosCache[m] = d;
        return d;
    }

    private static bool Usable(SkinnedMeshRenderer piel)
    {
        return piel != null && piel.enabled && piel.gameObject.activeInHierarchy &&
               piel.sharedMesh != null && piel.sharedMesh.isReadable;
    }

    // ------------------------------------------------------------------
    // TOCAR (en la maquina de quien dispara)
    // ------------------------------------------------------------------

    /// <summary>Donde da cada bala en la piel. Las que no la tocan no salen en la lista.</summary>
    public List<Toque> Tocar(Vector3 origen, Vector3[] dirs, float alcance)
    {
        Preparar();
        int n = dirs.Length;
        var cerca = new float[n];
        var toques = new Toque[n];
        for (int i = 0; i < n; i++) cerca[i] = alcance;
        var hay = new bool[n];
        var local = new Vector3[n];

        var horneada = new Mesh();
        for (int k = 0; k < _pieles.Length && k < 256; k++)
        {
            var piel = _pieles[k];
            if (!Usable(piel)) continue;
            piel.BakeMesh(horneada, false);
            var pos = horneada.vertices;
            var tris = piel.sharedMesh.triangles;       // la cortada, si ya le falta algo
            Quaternion inv = Quaternion.Inverse(piel.transform.rotation);
            Vector3 o = inv * (origen - piel.transform.position);
            for (int i = 0; i < n; i++) local[i] = (inv * dirs[i]).normalized;
            BoneWeight[] pesos = null;

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = pos[tris[t]], e1 = pos[tris[t + 1]] - a, e2 = pos[tris[t + 2]] - a, s = o - a;
                Vector3 q = Vector3.Cross(s, e1);
                float e2q = Vector3.Dot(e2, q);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Vector3.Cross(local[i], e2);
                    float det = Vector3.Dot(e1, p);
                    if (det < 1e-10f && det > -1e-10f) continue;
                    float f = 1f / det, u = f * Vector3.Dot(s, p);
                    if (u < 0f || u > 1f) continue;
                    float v = f * Vector3.Dot(local[i], q);
                    if (v < 0f || u + v > 1f) continue;
                    float d = f * e2q;
                    if (d <= 0f || d >= cerca[i]) continue;

                    cerca[i] = d;
                    hay[i] = true;
                    if (pesos == null) pesos = DatosDe(Entera(piel)).pesos;
                    // El hueso que mas mueve la esquina mas cercana
                    int vert = u > 0.5f ? tris[t + 1] : v > 0.5f ? tris[t + 2] : tris[t];
                    toques[i].punto = origen + dirs[i].normalized * d;
                    toques[i].herida.piel = (byte)k;
                    toques[i].herida.hueso = (ushort)(vert < pesos.Length ? pesos[vert].boneIndex0 : 0);
                }
            }
        }
        Destroy(horneada);

        var lista = new List<Toque>();
        for (int i = 0; i < n; i++)
        {
            if (!hay[i]) continue;
            var t = toques[i];
            var hueso = HuesoDe(t.herida);
            if (hueso == null) continue;
            t.pieza = PiezaDe(hueso);
            t.herida.local = hueso.InverseTransformPoint(t.punto);
            t.herida.dir = Quaternion.Inverse(hueso.rotation) * dirs[i].normalized;
            lista.Add(t);
        }
        return lista;
    }

    private Transform HuesoDe(HeridaRed h)
    {
        if (h.piel >= _pieles.Length || _pieles[h.piel] == null) return null;
        var huesos = _pieles[h.piel].bones;
        return h.hueso < huesos.Length ? huesos[h.hueso] : null;
    }

    // La pieza mas concreta que contiene ese hueso: el antebrazo antes que el brazo
    private int PiezaDe(Transform hueso)
    {
        int mejor = -1;
        for (int i = 0; i < _piezas.Count; i++)
            if (!_piezas[i].cortada && _piezas[i].subarbol.Contains(hueso) &&
                (mejor < 0 || _piezas[i].subarbol.Count < _piezas[mejor].subarbol.Count)) mejor = i;
        return mejor;
    }

    // ------------------------------------------------------------------
    // MARCAR (en todas las maquinas)
    // ------------------------------------------------------------------

    public void Marcar(HeridaRed[] nuevas)
    {
        Preparar();
        var ajustes = AjustesGore.Cargar();
        if (!ajustes.activo || GameSettings.Gore < 2 || ajustes.herida == null || nuevas.Length == 0) return;

        // Juntar primero: varios perdigones seguidos hacen una herida grande
        var tocadas = new List<Herida>();
        foreach (var n in nuevas)
        {
            var hueso = HuesoDe(n);
            if (hueso == null) continue;
            Vector3 punto = hueso.TransformPoint(n.local);
            Herida junta = null;
            foreach (var h in _heridas)
                if (h.hueso != null && (h.hueso.TransformPoint(h.local) - punto).sqrMagnitude <
                    ajustes.juntarHeridas * ajustes.juntarHeridas) { junta = h; break; }
            if (junta != null)
            {
                if (junta.nivel >= 2) continue;
                junta.nivel = 2;
                Quitar(junta);
            }
            else
            {
                junta = new Herida { hueso = hueso, local = n.local, dir = n.dir, nivel = 1 };
                _heridas.Add(junta);
            }
            if (!tocadas.Contains(junta)) tocadas.Add(junta);
        }
        while (_heridas.Count > ajustes.maxHeridas)
        {
            Quitar(_heridas[0]);
            tocadas.Remove(_heridas[0]);
            _heridas.RemoveAt(0);
        }
        if (tocadas.Count == 0) return;

        var horneada = new Mesh();
        foreach (var piel in _pieles)
        {
            if (!Usable(piel)) continue;
            piel.BakeMesh(horneada, false);
            var pos = horneada.vertices;
            var tris = piel.sharedMesh.triangles;
            foreach (var h in tocadas) CrearCapa(h, piel, pos, tris, ajustes);
        }
        Destroy(horneada);
    }

    private static void Quitar(Herida h)
    {
        foreach (var c in h.capas) Soltar(c);
        h.capas.Clear();
    }

    private static void Soltar(Capa c)
    {
        if (c.copia != null) Destroy(c.copia.gameObject);
        if (c.malla != null) Destroy(c.malla);
    }

    private void CrearCapa(Herida h, SkinnedMeshRenderer piel, Vector3[] pos, int[] tris, AjustesGore ajustes)
    {
        Quaternion inv = Quaternion.Inverse(piel.transform.rotation);
        Vector3 centro = inv * (h.hueso.TransformPoint(h.local) - piel.transform.position);
        Vector3 dir = inv * (h.hueso.rotation * h.dir);
        float r = h.nivel >= 2 ? ajustes.radioHeridaGrande : ajustes.radioHerida;

        var verts = new List<int>();
        Vector3 normal = Vector3.zero;
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            Vector3 a = pos[tris[t]], b = pos[tris[t + 1]], c = pos[tris[t + 2]];
            // Descartar rapido por la caja
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > centro.x + r || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < centro.x - r ||
                Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > centro.y + r || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < centro.y - r ||
                Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > centro.z + r || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < centro.z - r) continue;
            Vector3 n = Vector3.Cross(b - a, c - a);
            // Solo la cara por la que entra: la de detras no
            if (Vector3.Dot(n.normalized, dir) > 0.1f) continue;
            verts.Add(tris[t]); verts.Add(tris[t + 1]); verts.Add(tris[t + 2]);
            normal += n;
        }
        if (verts.Count == 0) return;
        normal = normal.sqrMagnitude > 1e-12f ? normal.normalized : -dir;

        // Proyectar la textura de frente, girada distinto en cada herida
        float giro = Mathf.Repeat((h.local.x + h.local.y * 3f + h.local.z * 7f) * 9137f, 360f);
        Vector3 ux = Quaternion.AngleAxis(giro, normal) *
                     Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 uy = Vector3.Cross(normal, ux);
        var uv = new List<Vector2>(verts.Count);
        foreach (int v in verts)
        {
            Vector3 rel = pos[v] - centro;
            uv.Add(new Vector2(0.5f + Vector3.Dot(rel, ux) / (2f * r), 0.5f + Vector3.Dot(rel, uy) / (2f * r)));
        }

        var capa = new Capa { piel = piel, vertices = verts, uv = uv };
        h.capas.Add(capa);
        Vestir(capa, h.nivel >= 2 ? ajustes.heridaGrande : ajustes.herida, pos);
    }

    // Hace (o rehace) la malla de una capa. Los vertices no se comparten entre
    // triangulos: son pocas decenas y asi es mas simple.
    private void Vestir(Capa capa, Material material, Vector3[] pose)
    {
        var d = DatosDe(Entera(capa.piel));
        int n = capa.vertices.Count;
        // Un pelo por encima de la piel. La malla de reposo puede ir en cm o en m:
        // la escala sale de comparar una arista con la misma ya en metros.
        float reposo = 0f, metros = 0f;
        for (int i = 0; i + 1 < n; i += 3)
        {
            reposo += Vector3.Distance(d.pos[capa.vertices[i]], d.pos[capa.vertices[i + 1]]);
            if (pose != null) metros += Vector3.Distance(pose[capa.vertices[i]], pose[capa.vertices[i + 1]]);
        }
        float alto = 0.002f * (metros > 1e-6f ? reposo / metros : 1f);

        var pos = new Vector3[n];
        var nor = new Vector3[n];
        var pesos = new BoneWeight[n];
        var tris = new int[n];
        for (int i = 0; i < n; i++)
        {
            int v = capa.vertices[i];
            nor[i] = v < d.nor.Length ? d.nor[v] : Vector3.up;
            pos[i] = d.pos[v] + nor[i] * alto;
            pesos[i] = d.pesos[v];
            tris[i] = i;
        }
        if (capa.malla == null) capa.malla = new Mesh { name = "Herida" };
        var m = capa.malla;
        m.Clear();
        m.vertices = pos;
        m.normals = nor;
        m.SetUVs(0, capa.uv);
        m.triangles = tris;
        m.boneWeights = pesos;
        m.bindposes = d.bind;
        m.RecalculateTangents();

        if (capa.copia == null)
        {
            var go = new GameObject("Herida");
            go.layer = capa.piel.gameObject.layer;
            go.transform.SetParent(capa.piel.transform, false);
            capa.copia = go.AddComponent<SkinnedMeshRenderer>();
            capa.copia.bones = capa.piel.bones;
            capa.copia.rootBone = capa.piel.rootBone;
            capa.copia.localBounds = capa.piel.localBounds;
            capa.copia.updateWhenOffscreen = capa.piel.updateWhenOffscreen;
            capa.copia.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            capa.copia.sharedMaterial = material;
        }
        capa.copia.sharedMesh = m;
    }

    // Al cortar: lo que habia en el miembro se va con el, lo demas se queda
    private void RepartirHeridas(SkinnedMeshRenderer piel, bool[] delTrozo, Vector3[] posiciones, Vector3[] normales,
                                 Transform objetoTrozo, TrozoGore datos)
    {
        for (int k = _heridas.Count - 1; k >= 0; k--)
        {
            var h = _heridas[k];
            for (int j = h.capas.Count - 1; j >= 0; j--)
            {
                var capa = h.capas[j];
                if (capa.piel != piel || capa.copia == null) continue;
                var quedan = new List<int>();
                var uvQuedan = new List<Vector2>();
                var pos = new List<Vector3>();
                var nor = new List<Vector3>();
                var uv = new List<Vector2>();
                for (int t = 0; t + 2 < capa.vertices.Count; t += 3)
                {
                    int dentro = 0;
                    for (int i = 0; i < 3; i++) if (delTrozo[capa.vertices[t + i]]) dentro++;
                    for (int i = 0; i < 3; i++)
                    {
                        int v = capa.vertices[t + i];
                        if (dentro < 2) { quedan.Add(v); uvQuedan.Add(capa.uv[t + i]); continue; }
                        Vector3 n = normales != null && v < normales.Length ? normales[v] : Vector3.up;
                        pos.Add(posiciones[v] + n * 0.002f);
                        nor.Add(n);
                        uv.Add(capa.uv[t + i]);
                    }
                }
                if (pos.Count == 0) continue;

                var fija = new Mesh { name = "Herida trozo" };
                fija.SetVertices(pos);
                fija.SetNormals(nor);
                fija.SetUVs(0, uv);
                var tris = new int[pos.Count];
                for (int i = 0; i < tris.Length; i++) tris[i] = i;
                fija.triangles = tris;
                fija.RecalculateTangents();
                datos.mallas.Add(fija);
                var go = new GameObject("Herida");
                go.layer = objetoTrozo.gameObject.layer;
                go.transform.SetParent(objetoTrozo, false);
                go.AddComponent<MeshFilter>().sharedMesh = fija;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = capa.copia.sharedMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (quedan.Count == 0) { Soltar(capa); h.capas.RemoveAt(j); continue; }
                capa.vertices = quedan;
                capa.uv = uvQuedan;
                Vestir(capa, null, posiciones);
            }
            if (h.capas.Count == 0) _heridas.RemoveAt(k);
        }
    }
}
