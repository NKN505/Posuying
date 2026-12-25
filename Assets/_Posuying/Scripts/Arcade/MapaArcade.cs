using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

// Construye en la escena el mapa que describe un PlanoArcade: suelo, bloques,
// vegetacion, puntos de aparicion y, en el servidor, las rutas de los enemigos.
//
// Cada maquina lo construye por su cuenta con la semilla que manda el anfitrion
// (ver ModoArcade). Va lejos del mapa de Historia, en la misma escena: asi la sala,
// el chat, las vidas y el cambio de anfitrion son los de siempre.
public class MapaArcade : MonoBehaviour
{
    public static MapaArcade Actual { get; private set; }

    /// <summary>Esquina del mapa Arcade en la escena.</summary>
    public static readonly Vector3 Origen = new Vector3(1200f, 0f, 0f);

    private const float Celda = 1f;         // detalle del suelo jugable
    private const float Borde = 8f;         // suelo detallado mas alla de la ultima calle
    private const float Fuera = 72f;        // montes de alrededor (la bruma tapa a ~48 m)

    public PlanoArcade Plano { get; private set; }
    public bool Listo { get; private set; }
    public bool RutasBien { get; private set; }
    public readonly List<SpawnPoint> puntosJugador = new List<SpawnPoint>();
    public Vector3 PuntoSalida { get; private set; }
    public Transform BloqueSalida { get; private set; }
    /// <summary>Milisegundos que ha costado, para vigilar moviles y web.</summary>
    public float Milisegundos { get; private set; }

    private readonly List<Mesh> _mallas = new List<Mesh>();
    private readonly List<NavMeshBuildSource> _fuentes = new List<NavMeshBuildSource>();
    private readonly List<BosqueDatos> _bosques = new List<BosqueDatos>();
    private NavMeshData _nav;
    private NavMeshDataInstance _navPuesto;
    private PaletaArcade _paleta;

    public static MapaArcade Crear()
    {
        var go = new GameObject("MapaArcade");
        go.transform.position = Origen;
        Actual = go.AddComponent<MapaArcade>();
        return Actual;
    }

    void OnDestroy()
    {
        if (Actual == this) Actual = null;
        if (_navPuesto.valid) _navPuesto.Remove();
        if (_nav != null) Destroy(_nav);
        foreach (var m in _mallas) Destroy(m);
        foreach (var b in _bosques) Destroy(b);
    }

    public Vector3 AEscena(Vector3 delPlano) => Origen + delPlano;
    public float AlturaEscena(Vector3 p) => Origen.y + Plano.Altura(p.x - Origen.x, p.z - Origen.z);

    // ---------- Construccion, repartida en varios frames ----------

    public IEnumerator Construir(int semilla, int nivel, int cuantasLlaves, bool conRutas)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        _paleta = PaletaArcade.Cargar();
        if (_paleta == null) { Debug.LogError("[Arcade] Falta Resources/Arcade/PaletaArcade (Posuying > Arcade > Generar todo)"); yield break; }

        Plano = new PlanoArcade(semilla, nivel, _paleta.bloques, cuantasLlaves);
        yield return null;

        // Suelo jugable a trozos: se dibuja y se calcula la fisica solo de los cercanos
        float desde = -Borde, total = PlanoArcade.Lado + 2f * Borde;
        const int trozos = 6;
        int celdas = Mathf.CeilToInt(total / Celda / trozos);
        for (int a = 0; a < trozos; a++)
        {
            for (int b = 0; b < trozos; b++)
                Trozo(desde + a * celdas * Celda, desde + b * celdas * Celda, celdas, celdas, Celda, true, 0f);
            yield return null;
        }
        float hasta = desde + trozos * celdas * Celda;

        // Los montes de alrededor, con poco detalle
        const float grande = 4f;
        int largo = Mathf.CeilToInt((hasta - desde + 2f * Fuera) / grande), ancho = Mathf.CeilToInt(Fuera / grande) + 1;
        Trozo(desde - Fuera, desde - Fuera, largo, ancho, grande, false, -0.35f);
        Trozo(desde - Fuera, hasta - grande, largo, ancho, grande, false, -0.35f);
        int lados = Mathf.CeilToInt((hasta - desde) / grande);
        Trozo(desde - Fuera, desde, ancho, lados, grande, false, -0.35f);
        Trozo(hasta - grande, desde, ancho, lados, grande, false, -0.35f);
        Muros();
        yield return null;

        // Bloques
        var azar = new AzarArcade(semilla ^ 0x5bd1e995);
        int n = 0;
        foreach (var s in Plano.solares)
        {
            PonerBloque(s, azar);
            if (++n % 3 == 0) yield return null;
        }

        Plantar(azar);
        yield return null;
        Puntos();

        if (conRutas) yield return Rutas();
        else RutasBien = true;

        // Si en alguna plataforma no se crea la colision de una pieza, se atraviesa: que quede en el registro
        int solidas = 0, vacias = 0;
        foreach (var c in GetComponentsInChildren<MeshCollider>())
        {
            solidas++;
            if (c.bounds.size == Vector3.zero) vacias++;
        }
        if (vacias > 0) Debug.LogError("[Arcade] " + vacias + " piezas se atraviesan: no se ha creado su colision");

        Milisegundos = reloj.ElapsedMilliseconds;
        Listo = true;
        Debug.Log("[Arcade] Mapa listo: semilla " + semilla + ", nivel " + nivel + ", " + Milisegundos + " ms, " +
                  Plano.solares.Count + " parcelas, " + Plano.llaves.Count + " llaves, " + solidas + " mallas solidas, rutas " + (RutasBien ? "bien" : "MAL"));
    }

    private void Trozo(float x0, float z0, int nx, int nz, float paso, bool jugable, float hundir)
    {
        int cols = nx + 1, filas = nz + 1;
        var v = new Vector3[cols * filas];
        var nor = new Vector3[v.Length];
        var col = new Color32[v.Length];
        for (int j = 0; j < filas; j++)
            for (int i = 0; i < cols; i++)
            {
                float x = x0 + i * paso, z = z0 + j * paso;
                int k = j * cols + i;
                v[k] = new Vector3(x, Plano.Altura(x, z) + hundir, z);
                // La normal sale de la propia altura: entre trozos no se ve la costura
                float e = paso * 0.5f;
                nor[k] = new Vector3(Plano.Altura(x - e, z) - Plano.Altura(x + e, z), 2f * e,
                                     Plano.Altura(x, z - e) - Plano.Altura(x, z + e)).normalized;
                col[k] = Plano.SueloEn(x, z);
            }

        var t = new int[nx * nz * 6];
        int q = 0;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * cols + i;
                t[q++] = k; t[q++] = k + cols; t[q++] = k + 1;
                t[q++] = k + 1; t[q++] = k + cols; t[q++] = k + cols + 1;
            }

        var malla = new Mesh { name = "SueloArcade" };
        if (v.Length > 65000) malla.indexFormat = IndexFormat.UInt32;
        malla.vertices = v; malla.normals = nor; malla.colors32 = col; malla.triangles = t;
        malla.RecalculateBounds();
        _mallas.Add(malla);

        var go = new GameObject(jugable ? "Suelo" : "Montes");
        go.transform.SetParent(transform, false);
        go.isStatic = false;
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = _paleta.terreno;
        if (!jugable) r.shadowCastingMode = ShadowCastingMode.Off;
        if (!jugable) return;

        go.AddComponent<MeshCollider>().sharedMesh = malla;
        _fuentes.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Mesh, sourceObject = malla,
            transform = go.transform.localToWorldMatrix, area = 0
        });
    }

    // Paredes invisibles al pie de los montes
    private void Muros()
    {
        float l = PlanoArcade.Lado, c = l * 0.5f, m = 4.5f;
        Muro(new Vector3(c, 10f, -m), new Vector3(l + 20f, 60f, 1f));
        Muro(new Vector3(c, 10f, l + m), new Vector3(l + 20f, 60f, 1f));
        Muro(new Vector3(-m, 10f, c), new Vector3(1f, 60f, l + 20f));
        Muro(new Vector3(l + m, 10f, c), new Vector3(1f, 60f, l + 20f));
    }

    private void Muro(Vector3 centro, Vector3 tamano)
    {
        var go = new GameObject("Limite");
        go.layer = 2;   // Ignore Raycast: no para balas ni lineas de vision
        go.transform.SetParent(transform, false);
        go.transform.localPosition = centro;
        go.AddComponent<BoxCollider>().size = tamano;
    }

    // ---------- Bloques ----------

    private void PonerBloque(PlanoArcade.Solar s, AzarArcade azar)
    {
        if (s.bloque == null) return;
        var b = Instantiate(s.bloque, transform);
        b.name = s.bloque.name;
        b.transform.localPosition = s.Centro;
        b.transform.localRotation = Quaternion.Euler(0f, s.giro * 90f, 0f);
        if (s == Plano.salida) BloqueSalida = b.transform;

        Repintar(b, Elegir(_paleta.muros, azar), Elegir(_paleta.chapas, azar));

        foreach (var o in s.bloque.obstaculos) Estorbo(b.transform.localToWorldMatrix * Matrix4x4.Translate(o.centro), o.tamano);
    }

    private static Material Elegir(Material[] de, AzarArcade azar) =>
        de == null || de.Length == 0 ? null : de[azar.Entero(0, de.Length)];

    // Cada edificio con su color de pared y de chapa
    private void Repintar(BloqueArcade b, Material muro, Material chapa)
    {
        foreach (var r in b.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            bool cambia = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (muro != null && mats[i] == _paleta.muro) { mats[i] = muro; cambia = true; }
                else if (chapa != null && mats[i] == _paleta.chapa) { mats[i] = chapa; cambia = true; }
            }
            if (cambia) r.sharedMaterials = mats;
        }
    }

    // Zona por la que no se puede andar. Con cajas y no con las mallas: es mucho mas
    // rapido y no hay que dejar los modelos legibles en las builds.
    private void Estorbo(Matrix4x4 donde, Vector3 tamano)
    {
        _fuentes.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box, size = tamano, transform = donde, area = 1   // 1 = Not Walkable
        });
    }

    // ---------- Vegetacion ----------

    private void Plantar(AzarArcade azar)
    {
        var base_ = Resources.Load<BosqueDatos>("Bosque/BosqueDatos");
        if (base_ == null) return;

        var pinos = new Siembra();
        var plantas = new Siembra();
        float l = PlanoArcade.Lado;

        // El monte de alrededor: pinar cerrado
        for (float x = -Fuera + 4f; x < l + Fuera - 4f; x += 4.2f)
            for (float z = -Fuera + 4f; z < l + Fuera - 4f; z += 4.2f)
            {
                float px = x + azar.Entre(-1.7f, 1.7f), pz = z + azar.Entre(-1.7f, 1.7f);
                float r = azar.Valor(), giro = azar.Entre(0f, 360f), tam = azar.Entre(0.75f, 1.2f);
                float f = Mathf.Max(Mathf.Max(-px, px - l), Mathf.Max(-pz, pz - l));
                if (f < 5.5f || r > 0.85f) continue;
                pinos.Anadir(Suelo(px, pz, -0.15f), giro, tam, (byte)TipoPino(r / 0.85f));
            }

        // Dentro: segun lo frondoso de cada bloque, sin tapar lo construido
        foreach (var s in Plano.solares)
        {
            float v = s.bloque != null ? s.bloque.vegetacion : 0.6f;
            float area = s.zona.width * s.zona.height;

            int intentos = Mathf.RoundToInt(area * 0.03f * v);
            for (int k = 0; k < intentos; k++)
            {
                float x = azar.Entre(s.zona.xMin + 2.5f, s.zona.xMax - 2.5f), z = azar.Entre(s.zona.yMin + 2.5f, s.zona.yMax - 2.5f);
                float r = azar.Valor(), giro = azar.Entre(0f, 360f), tam = azar.Entre(0.6f, 1f);
                if (!Despejado(s, x, z, 1.6f) || CercaDeLlave(x, z, 2.5f)) continue;
                pinos.Anadir(Suelo(x, z, -0.1f), giro, tam, (byte)TipoPino(r));
                Tronco(x, z, tam);
            }

            // Hierba y helechos: en el borde de cualquier parcela y por dentro si es de campo
            var tipo = s.bloque != null ? s.bloque.suelo : BloqueArcade.Suelo.Hierba;
            int matas = Mathf.RoundToInt(area * (tipo == BloqueArcade.Suelo.Hierba ? 0.55f : 0.3f));
            for (int k = 0; k < matas; k++)
            {
                float x = azar.Entre(s.zona.xMin, s.zona.xMax), z = azar.Entre(s.zona.yMin, s.zona.yMax);
                float r = azar.Valor(), giro = azar.Entre(0f, 360f), tam = azar.Entre(0.7f, 1.4f);
                Color c = Plano.SueloEn(x, z);
                if (c.b < 0.3f || !Despejado(s, x, z, 0.3f)) continue;
                plantas.Anadir(Suelo(x, z, -0.03f), giro, tam, (byte)(r < 0.72f ? 0 : r < 0.92f ? 1 : 2));
            }
        }

        // Arcenes
        int arcenes = Mathf.RoundToInt(l * l * 0.05f);
        for (int k = 0; k < arcenes; k++)
        {
            float x = azar.Entre(-3.5f, l + 3.5f), z = azar.Entre(-3.5f, l + 3.5f);
            float r = azar.Valor(), giro = azar.Entre(0f, 360f), tam = azar.Entre(0.6f, 1.2f);
            if (Plano.SolarEn(x, z) != null || Plano.SueloEn(x, z).b < 0.45f) continue;
            plantas.Anadir(Suelo(x, z, -0.03f), giro, tam, (byte)(r < 0.85f ? 0 : 1));
        }

        Color tinte = _paleta.hierbaPorNivel != null && _paleta.hierbaPorNivel.Length >= Plano.nivel
            ? _paleta.hierbaPorNivel[Plano.nivel - 1] : Color.white;
        var bosque = pinos.Datos(null, null, null, null);
        bosque.arboles = base_.arboles;
        PonerBosque(bosque);
        if (_paleta.plantas != null && _paleta.plantas.Length >= 3)
        {
            // Las plantas son para ver de cerca: de lejos no se dibujan
            var datos = plantas.Datos(_paleta.plantas, new Mesh[_paleta.plantas.Length], _paleta.hojasPlantas, _paleta.hojasPlantas);
            PonerBosque(datos);
        }
        _tinteHierba = tinte;
        foreach (var r in GetComponentsInChildren<MeshRenderer>())
            if (r.sharedMaterial == _paleta.terreno) Tenir(r);
    }

    private Color _tinteHierba = Color.white;
    private MaterialPropertyBlock _bloqueTinte;
    private void Tenir(Renderer r)
    {
        if (_bloqueTinte == null)
        {
            _bloqueTinte = new MaterialPropertyBlock();
            _bloqueTinte.SetColor("_TinteHierba", _tinteHierba);
        }
        r.SetPropertyBlock(_bloqueTinte);
    }

    private static int TipoPino(float r) => r < 0.35f ? 0 : r < 0.65f ? 1 : r < 0.88f ? 2 : 3;
    private Vector3 Suelo(float x, float z, float mas) => Origen + new Vector3(x, Plano.Altura(x, z) + mas, z);

    private void PonerBosque(BosqueDatos d)
    {
        _bosques.Add(d);
        Bosque.Crear(transform, d);
    }

    private void Tronco(float x, float z, float tam)
    {
        var go = new GameObject("Tronco");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(x, Plano.Altura(x, z) + 2f, z);
        var c = go.AddComponent<CapsuleCollider>();
        c.radius = 0.28f * tam;
        c.height = 5f;
        Estorbo(go.transform.localToWorldMatrix, new Vector3(0.5f, 4.5f, 0.5f));
    }

    private static bool Despejado(PlanoArcade.Solar s, float x, float z, float margen)
    {
        if (s.bloque == null) return true;
        Vector3 local = Quaternion.Euler(0f, -s.giro * 90f, 0f) * (new Vector3(x, 0f, z) - new Vector3(s.zona.center.x, 0f, s.zona.center.y));
        foreach (var o in s.bloque.obstaculos)
            if (Mathf.Abs(local.x - o.centro.x) < o.tamano.x * 0.5f + margen &&
                Mathf.Abs(local.z - o.centro.z) < o.tamano.z * 0.5f + margen) return false;
        return true;
    }

    private bool CercaDeLlave(float x, float z, float margen)
    {
        foreach (var k in Plano.llaves)
            if ((new Vector2(k.x, k.z) - new Vector2(x, z)).sqrMagnitude < margen * margen) return true;
        return false;
    }

    // Lista de plantas que acaba en un BosqueDatos (el mismo dibujado que el pinar de Historia)
    private class Siembra
    {
        private const float Tam = 32f;
        private readonly List<Vector3> _pos = new List<Vector3>();
        private readonly List<float> _giro = new List<float>(), _tam = new List<float>();
        private readonly List<byte> _tipo = new List<byte>();

        public void Anadir(Vector3 p, float giro, float tam, byte tipo)
        {
            _pos.Add(p); _giro.Add(giro); _tam.Add(tam); _tipo.Add(tipo);
        }

        public BosqueDatos Datos(Mesh[] cerca, Mesh[] lejos, Material tronco, Material hojas)
        {
            var d = ScriptableObject.CreateInstance<BosqueDatos>();
            d.escena = "";
            d.pinosCerca = cerca; d.pinosLejos = lejos; d.tronco = tronco; d.hojas = hojas;
            d.tamTrozo = Tam;
            d.origenTrozos = new Vector2(Origen.x - Fuera - Borde, Origen.z - Fuera - Borde);
            d.trozosX = d.trozosZ = Mathf.CeilToInt((PlanoArcade.Lado + 2f * (Fuera + Borde)) / Tam) + 1;

            int nt = d.trozosX * d.trozosZ, n = _pos.Count;
            var trozo = new int[n];
            d.inicioTrozo = new int[nt + 1];
            for (int i = 0; i < n; i++)
            {
                int tx = Mathf.Clamp((int)((_pos[i].x - d.origenTrozos.x) / Tam), 0, d.trozosX - 1);
                int tz = Mathf.Clamp((int)((_pos[i].z - d.origenTrozos.y) / Tam), 0, d.trozosZ - 1);
                trozo[i] = tz * d.trozosX + tx;
                d.inicioTrozo[trozo[i] + 1]++;
            }
            for (int t = 0; t < nt; t++) d.inicioTrozo[t + 1] += d.inicioTrozo[t];

            var sig = (int[])d.inicioTrozo.Clone();
            d.posicion = new Vector3[n]; d.rumbo = new float[n]; d.escala = new float[n]; d.tipo = new byte[n];
            for (int i = 0; i < n; i++)
            {
                int k = sig[trozo[i]]++;
                d.posicion[k] = _pos[i]; d.rumbo[k] = _giro[i]; d.escala[k] = _tam[i]; d.tipo[k] = _tipo[i];
            }
            return d;
        }
    }

    // ---------- Puntos de aparicion ----------

    private void Puntos()
    {
        // Todo el mapa cuenta como el "tercio" del nivel: la horda, los especiales y
        // la musica siguen funcionando igual que en Historia
        var zona = new GameObject("ZonaNivel");
        zona.transform.SetParent(transform, false);
        zona.transform.localPosition = new Vector3(PlanoArcade.Lado * 0.5f, 10f, PlanoArcade.Lado * 0.5f);
        var zt = zona.AddComponent<ZonaTercio>();
        zt.tercio = Plano.nivel;
        zt.tamano = new Vector3(PlanoArcade.Lado + 20f, 120f, PlanoArcade.Lado + 20f);

        // Jugadores: en el bloque de inicio, mirando al centro del mapa
        var ini = Plano.inicio;
        Vector3 haciaDentro = new Vector3(PlanoArcade.Lado * 0.5f, 0f, PlanoArcade.Lado * 0.5f) - new Vector3(ini.Centro.x, 0f, ini.Centro.z);
        var libres = ini.bloque != null ? ini.bloque.libres : new Vector3[0];
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = libres.Length > 0 ? ini.AMapa(libres[k % libres.Length]) : ini.Centro;
            var go = new GameObject("SpawnJugador_" + k);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = p + Vector3.up * 0.1f;
            go.transform.localRotation = Quaternion.LookRotation(haciaDentro);
            var sp = go.AddComponent<SpawnPoint>();
            sp.tercio = Plano.nivel;
            puntosJugador.Add(sp);
        }

        // Enemigos: en cada parcela (menos la de inicio) y en los cruces
        foreach (var s in Plano.solares)
        {
            if (s == ini || s.bloque == null) continue;
            int cuantos = Mathf.Min(s.bloque.doble ? 7 : 4, s.bloque.libres.Length);
            for (int k = 0; k < cuantos; k++) PuntoEnemigo(s.AMapa(s.bloque.libres[k]));
        }
        for (int i = 0; i <= PlanoArcade.N; i++)
            for (int j = 0; j <= PlanoArcade.N; j++)
            {
                float x = i * PlanoArcade.Paso + PlanoArcade.Calle * 0.5f, z = j * PlanoArcade.Paso + PlanoArcade.Calle * 0.5f;
                if (Plano.SolarEn(x, z) == null) PuntoEnemigo(new Vector3(x, Plano.Altura(x, z), z));
            }

        // La salida: el objeto "Salida" del bloque, o su centro
        var marca = BloqueSalida != null ? BloqueSalida.Find("Salida") : null;
        PuntoSalida = marca != null ? marca.position : AEscena(Plano.salida.Centro);
    }

    private void PuntoEnemigo(Vector3 p)
    {
        var go = new GameObject("SpawnEnemigo");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = p;
        go.AddComponent<EnemySpawnPoint>();
    }

    // ---------- Rutas de los enemigos (solo servidor) ----------

    private IEnumerator Rutas()
    {
        var ajustes = NavMesh.GetSettingsByID(0);
        ajustes.overrideVoxelSize = true;
        ajustes.voxelSize = 0.2f;           // el mapa es abierto: no hace falta mas detalle
        ajustes.overrideTileSize = true;
        ajustes.tileSize = 128;

        float l = PlanoArcade.Lado;
        var limites = new Bounds(Origen + new Vector3(l * 0.5f, 8f, l * 0.5f), new Vector3(l + 6f, 60f, l + 6f));
        _nav = new NavMeshData(0);
        _navPuesto = NavMesh.AddNavMeshData(_nav);
        var tarea = NavMeshBuilder.UpdateNavMeshDataAsync(_nav, ajustes, _fuentes, limites);
        while (!tarea.isDone) yield return null;

        // Comprobacion: desde el inicio se llega a todas las llaves y a la salida
        RutasBien = puntosJugador.Count > 0 && Alcanzable(PuntoSalida);
        foreach (var k in Plano.llaves) RutasBien &= Alcanzable(AEscena(k));
    }

    public bool Alcanzable(Vector3 destino)
    {
        var ruta = new NavMeshPath();
        return NavMesh.SamplePosition(puntosJugador[0].transform.position, out NavMeshHit a, 3f, NavMesh.AllAreas) &&
               NavMesh.SamplePosition(destino, out NavMeshHit b, 3f, NavMesh.AllAreas) &&
               NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, ruta) &&
               ruta.status == NavMeshPathStatus.PathComplete;
    }
}
