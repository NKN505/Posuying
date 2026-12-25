using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Uso = BloqueArcade.Uso;
using Suelo = BloqueArcade.Suelo;

// Monta todo lo del modo Arcade a partir de lo que ya hay en el proyecto:
//   - materiales con textura (Arte/Arcade/Texturas, CC0 de ambientCG),
//   - plantas,
//   - los BLOQUES: parcelas con los edificios del mapa de Historia, vehiculos y objetos,
//   - y la paleta de Resources que lee el juego.
//
// Para cambiar un bloque o anadir otro: editar Recetas() y volver a lanzar
// Posuying > Arcade > Generar todo. Los prefabs se rehacen enteros, asi que no
// conviene retocarlos a mano.
public static class GenerarArcade
{
    private const string Arte = "Assets/_Posuying/Arte/";
    private const string Texturas = Arte + "Arcade/Texturas/";
    private const string Materiales = Arte + "Arcade/Materiales/";
    private const string Mallas = Arte + "Arcade/Mallas/";
    private const string Prefabs = "Assets/_Posuying/Prefabs/Arcade/";
    private const string RutaPaleta = "Assets/_Posuying/Resources/Arcade/PaletaArcade.asset";

    [MenuItem("Posuying/Arcade/Generar todo")]
    public static void Todo()
    {
        foreach (var c in new[] { Materiales, Mallas, Prefabs, Path.GetDirectoryName(RutaPaleta) }) Directory.CreateDirectory(c);
        AssetDatabase.Refresh();
        AjustarTexturas();
        var paleta = AssetDatabase.LoadAssetAtPath<PaletaArcade>(RutaPaleta);
        if (paleta == null)
        {
            paleta = ScriptableObject.CreateInstance<PaletaArcade>();
            AssetDatabase.CreateAsset(paleta, RutaPaleta);
        }
        CrearMateriales(paleta);
        CrearPlantas(paleta);
        paleta.llaves = new[] { "Casco", "Espada", "Escudo", "Armadura" }
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Posuying/Puertas/Llaves/Llave_" + n + ".fbx")).Where(g => g != null).ToArray();
        paleta.alijo = CrearAlijo();
        paleta.bloques = Recetas();
        EditorUtility.SetDirty(paleta);
        AssetDatabase.SaveAssets();
        Debug.Log("[Arcade] " + paleta.bloques.Length + " bloques generados");
    }

    // ---------- Texturas y materiales ----------

    private static void AjustarTexturas()
    {
        foreach (string f in Directory.GetFiles(Texturas, "*.jpg"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
            bool normal = f.EndsWith("_Normal.jpg");
            var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == tipo && ti.anisoLevel == 4 && ti.maxTextureSize == 1024) continue;
            ti.textureType = tipo;
            ti.maxTextureSize = 1024;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Repeat;
            // En movil y web, la mitad: se ve casi igual y ocupa la cuarta parte
            foreach (string p in new[] { "Android", "WebGL" })
            {
                var s = ti.GetPlatformTextureSettings(p);
                s.overridden = true;
                s.maxTextureSize = 512;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }
    }

    private static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + n + ".jpg");

    private static Material Guardar(string nombre, Shader shader)
    {
        string ruta = Materiales + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static readonly Dictionary<string, Material> _mat = new Dictionary<string, Material>();

    private static Material Sup(string nombre, string textura, Color tinte, float escala, float brillo = 0.12f, float metal = 0f, float relieve = 1f)
    {
        var m = Guardar("Arcade_" + nombre, Shader.Find("Posuying/Arcade Superficie"));
        m.SetTexture("_BaseMap", Tex(textura + "_Color"));
        m.SetTexture("_BumpMap", Tex(textura + "_Normal"));
        m.SetColor("_BaseColor", tinte);
        m.SetFloat("_Escala", escala);
        m.SetFloat("_Brillo", brillo);
        m.SetFloat("_Metal", metal);
        m.SetFloat("_Relieve", relieve);
        _mat[nombre] = m;
        return m;
    }

    private static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    private static void CrearMateriales(PaletaArcade p)
    {
        _mat.Clear();
        p.muro = Sup("Muro", "Yeso", C("CFC8B8"), 0.4f);
        p.muros = new[]
        {
            p.muro, Sup("Muro_Ocre", "Yeso", C("C9A878"), 0.4f), Sup("Muro_Verde", "Yeso", C("9DAE96"), 0.4f),
            Sup("Muro_Azul", "Yeso", C("93A6B0"), 0.4f), Sup("Muro_Rojizo", "Yeso", C("B98A78"), 0.4f)
        };
        p.chapa = Sup("Chapa", "Chapa", C("A08C7C"), 0.35f, 0.3f, 0.3f);
        p.chapas = new[]
        {
            p.chapa, Sup("Chapa_Oxido", "Chapa", C("A66A45"), 0.35f, 0.2f, 0.2f), Sup("Chapa_Azul", "Chapa", C("6F8A99"), 0.35f, 0.3f, 0.3f),
            Sup("Chapa_Verde", "Chapa", C("76876A"), 0.35f, 0.3f, 0.3f)
        };
        Sup("Ladrillo", "Ladrillo", C("D8C4BA"), 0.6f);
        Sup("Piedra", "Piedra", C("C4C0B8"), 0.4f);
        Sup("Hormigon", "Hormigon", C("D6D2CA"), 0.35f);
        Sup("Madera", "Madera", C("D8C4AC"), 0.55f);
        Sup("MaderaClara", "Madera", C("FFE6C0"), 0.7f);
        Sup("Teja", "Teja", C("C8CCD8"), 0.8f, 0.25f);
        Sup("Metal", "Metal", C("B8B8B8"), 0.6f, 0.4f, 0.6f);
        Sup("Paja", "Paja", C("E2C88E"), 0.6f, 0.05f);
        Sup("Lona", "Tela", C("A8AC82"), 0.9f, 0.05f);
        Sup("Tela", "Tela", C("FFE8C8"), 1.2f, 0.05f);
        Sup("Tierra", "Tierra", C("D2BEA6"), 0.35f, 0.05f);
        Sup("Asfalto", "Asfalto", C("FFFFFF"), 0.3f, 0.25f);
        Sup("Pintura", "Yeso", C("A8433A"), 0.6f, 0.25f);
        Sup("Goma", "Hormigon", C("4A4A4C"), 1.5f, 0.2f);
        Sup("Oliva", "Metal", C("8A9468"), 0.7f, 0.2f, 0.1f);
        Sup("Barro", "Tierra", C("C08A62"), 1.2f, 0.2f);

        var negro = Guardar("Arcade_Oscuro", Shader.Find("Universal Render Pipeline/Unlit"));
        negro.SetColor("_BaseColor", new Color(0.004f, 0.004f, 0.006f));
        _mat["Oscuro"] = negro;

        p.terreno = Guardar("Arcade_Terreno", Shader.Find("Posuying/Arcade Terreno"));
        foreach (string t in new[] { "Asfalto", "Tierra", "Hierba", "Roca" })
        {
            p.terreno.SetTexture("_" + t, Tex(t + "_Color"));
            p.terreno.SetTexture("_" + t + "N", Tex(t + "_Normal"));
        }
        p.terreno.SetColor("_TinteTierra", C("D8C6B0"));
        p.terreno.SetColor("_TinteHierba", C("C8D0B0"));
        p.hierbaPorNivel = new[] { C("BCC8AC"), C("C8C89A"), C("A8AA98") };
        EditorUtility.SetDirty(p.terreno);
    }

    // Los materiales de los modelos se llaman por lo que son (04_Rel_Ladrillo,
    // 46_Csl_Teja...): de ahi sale la textura. Lo primero que coincide manda.
    private static readonly (string trozo, string material)[] Tabla =
    {
        ("Hueco", "Oscuro"), ("Ladrillo", "Ladrillo"), ("Teja", "Teja"), ("Caballete", "Teja"), ("Paja", "Paja"),
        ("Chapa", "Chapa"), ("Cubierta", "Chapa"), ("Marquesina", "Chapa"), ("Oxido", "Metal"),
        ("Lona", "Lona"), ("Saco", "Lona"), ("Manta", "Lona"), ("Puesto", "MaderaClara"), ("Genero", "Tela"), ("Tela", "Tela"), ("Papel", "Tela"),
        ("Tabla", "MaderaClara"), ("Tablero", "MaderaClara"), ("Alero", "Madera"), ("Madera", "Madera"), ("Mueble", "Madera"), ("Mobiliario", "Madera"), ("Caja", "Oliva"), ("Carpinteria", "Madera"),
        ("Oliva", "Oliva"), ("Rotulo", "Pintura"), ("Pintura", "Pintura"), ("Surtidor", "Pintura"), ("Gaso_Props", "Oliva"),
        ("Escombro", "Hormigon"), ("Piedra", "Piedra"), ("Zocalo", "Piedra"), ("Remate", "Piedra"),
        ("Asfalto", "Asfalto"), ("Prop_Barro", "Barro"), ("Tierra", "Tierra"),
        ("Barro", "Muro"), ("Tapial", "Muro"), ("Enlucido", "Muro"), ("Muro", "Muro"), ("Tabique", "Muro"), ("Planta", "Muro"), ("Estructura", "Muro"), ("Corredor", "Muro"),
        ("Detalle", "Hormigon"), ("Hormigon", "Hormigon"), ("Forjado", "Hormigon"), ("Escalera", "Hormigon"), ("Suelo", "Hormigon"), ("Pavimento", "Hormigon"), ("Taller", "Metal"), ("Carga", "Madera"), ("Hierro", "Metal"),
        ("Metal", "Metal"), ("Acero", "Metal"), ("Alambre", "Metal"), ("Goma", "Goma"), ("Lit", "Hormigon")
    };

    private static Material Material(Material original)
    {
        if (original == null) return _mat["Hormigon"];
        foreach (var (trozo, material) in Tabla)
            if (original.name.IndexOf(trozo, System.StringComparison.OrdinalIgnoreCase) >= 0) return _mat[material];
        return original;   // cristal, cromo, faros... ya tienen su color
    }

    // ---------- Plantas ----------

    private static void CrearPlantas(PaletaArcade p)
    {
        var m = Guardar("Arcade_Plantas", Shader.Find("Universal Render Pipeline/Simple Lit"));
        m.SetColor("_BaseColor", C("5E6B3C"));
        m.SetFloat("_SpecularHighlights", 0f);
        m.enableInstancing = true;
        p.hojasPlantas = m;
        p.plantas = new[]
        {
            Malla("Mata", Hojas(18, 0.18f, 0.2f, 0.5f, 0.022f, 0.35f, 3)),
            Malla("Helecho", Hojas(18, 0.04f, 0.28f, 0.5f, 0.045f, 1f, 5)),
            Malla("Arbusto", Hojas(60, 0.32f, 0.4f, 1.05f, 0.07f, 0.8f, 9))
        };
    }

    private static Mesh Malla(string nombre, Mesh nueva)
    {
        string ruta = Mallas + nombre + ".asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
        if (m == null) { nueva.name = nombre; AssetDatabase.CreateAsset(nueva, ruta); return nueva; }
        EditorUtility.CopySerialized(nueva, m);
        m.name = nombre;
        return m;
    }

    // Un punado de hojas de dos tramos que se abren hacia fuera, vistas por las dos caras.
    // Submalla 0 vacia: el dibujado del bosque espera tronco (0) y hojas (1).
    private static Mesh Hojas(int n, float radio, float altoMin, float altoMax, float ancho, float caida, int semilla)
    {
        var azar = new AzarArcade(semilla);
        var v = new List<Vector3>(); var nor = new List<Vector3>(); var t = new List<int>();
        for (int k = 0; k < n; k++)
        {
            float a = azar.Entre(0f, Mathf.PI * 2f), r = radio * Mathf.Sqrt(azar.Valor());
            Vector3 fuera = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), lado = new Vector3(-fuera.z, 0f, fuera.x) * ancho;
            float alto = azar.Entre(altoMin, altoMax);
            Vector3 b = fuera * r, medio = b + Vector3.up * alto * 0.6f + fuera * alto * caida * 0.3f, punta = b + Vector3.up * alto * (1f - caida * 0.25f) + fuera * alto * caida;
            int i = v.Count;
            v.AddRange(new[] { b - lado * 0.6f, b + lado * 0.6f, medio - lado, medio + lado, punta });
            // Normales casi hacia arriba: que la hierba coja la luz como el suelo
            for (int q = 0; q < 5; q++) nor.Add((Vector3.up + fuera * 0.4f).normalized);
            foreach (var tri in new[] { new[] { 0, 2, 1 }, new[] { 1, 2, 3 }, new[] { 2, 4, 3 } })
            {
                t.AddRange(new[] { i + tri[0], i + tri[1], i + tri[2] });
                t.AddRange(new[] { i + tri[0], i + tri[2], i + tri[1] });
            }
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetNormals(nor);
        m.subMeshCount = 2;
        m.SetTriangles(new int[0], 0);
        m.SetTriangles(t, 1);
        m.RecalculateBounds();
        return m;
    }

    // ---------- Edificios del mapa de Historia ----------

    private class Edificio
    {
        public string mapa;          // que FBX
        public string[] trozos;      // objetos que lo forman (con * al final: los que empiezan asi)
        public bool cerrado = true;  // no se entra: lo de dentro queda a oscuras y tapado
        public bool relleno = true;  // poner esa oscuridad (las tiendas ya son macizas)
        public float alto = 2.7f;    // alto de la oscuridad (menos que el techo)
        // Metros desde su punto mas bajo hasta el suelo de verdad. Casi todos traen cimientos
        // (pilares, zapatas) que en Historia van enterrados: si se quedan fuera, el edificio flota.
        // Cada valor deja el piso de la planta baja 2 o 3 cm por encima de la tierra.
        public float hundir = 0.25f;
        public Dictionary<string, float> bajar;  // lo que hay que bajar de mas algun trozo (en Historia estaban en cuesta)
        public float losa;                       // altura de una losa sin nada debajo: se le pone un zocalo de piedra
        public float escala = 1f;
    }

    private static readonly Dictionary<string, Edificio> Edificios = new Dictionary<string, Edificio>
    {
        // Con su plaza no cabia en lo llano de la parcela (30 m) y colgaba por los dos lados
        ["Comisaria"] = new Edificio { mapa = "1erTercio", trozos = new[] { "PB", "P1", "P2", "Tejado.003" }, losa = 1.58f, escala = 0.86f },
        ["Gasolinera"] = new Edificio { mapa = "1erTercio", trozos = new[] { "GAS_*" }, hundir = 0.11f },
        ["Viviendas"] = new Edificio { mapa = "1erTercio", trozos = new[] { "Escaleras A", "Escaleras B", "P1A", "P1B", "PbA", "PbB", "TejadoA", "TejadoB" }, hundir = 0.31f },
        ["RuinaA"] = new Edificio { mapa = "1erTercio", trozos = new[] { "Edificio destrozado" }, cerrado = false, hundir = 1.2f },
        ["RuinaB"] = new Edificio { mapa = "1erTercio", trozos = new[] { "Edificio destrozado.001" }, cerrado = false, hundir = 2.1f },
        ["Garita"] = new Edificio { mapa = "1erTercio", trozos = new[] { "Garita" }, alto = 2.3f },
        ["Almacen"] = new Edificio { mapa = "2doTercio", trozos = new[] { "AlmA_*" }, hundir = 1.5f },
        ["Casona"] = new Edificio { mapa = "2doTercio", trozos = new[] { "Exterior.001", "P1.003", "PB.003", "Tejadillo", "Tejado.002" }, hundir = 0.16f },
        ["Mercado"] = new Edificio { mapa = "2doTercio", trozos = new[] { "P1.001", "PB.001", "Puestos principales", "Tejado.001" }, hundir = 0.11f },
        ["Control"] = new Edificio { mapa = "3erTercio", trozos = new[] { "Caseta", "Inspeccion", "Torre", "TorreBJ" }, cerrado = false, hundir = 0.16f,
                                     bajar = new Dictionary<string, float> { ["Caseta"] = 2.14f, ["Torre"] = 1.79f, ["TorreBJ"] = 1.79f } },
        ["Cuartel"] = new Edificio { mapa = "3erTercio", trozos = new[] { "CP1", "CP2", "CPB" } },
        ["Tiendas"] = new Edificio { mapa = "3erTercio", trozos = new[] { "TE_*" }, relleno = false, hundir = 0.06f },
        ["Barracon"] = new Edificio { mapa = "3erTercio", trozos = new[] { "Barracon en obra" }, cerrado = false, hundir = 0.8f },
        ["Banos"] = new Edificio { mapa = "3erTercio", trozos = new[] { "Ba\u00f1os" }, alto = 2f, hundir = 0.16f },
        ["Comedor"] = new Edificio { mapa = "3erTercio", trozos = new[] { "Comedor" }, relleno = false, hundir = 0.21f },
        ["Montaje"] = new Edificio { mapa = "3erTercio", trozos = new[] { "Q3_EnMontaje" }, cerrado = false },
        ["Tropa"] = new Edificio { mapa = "3erTercio", trozos = new[] { "T1_Tropa" } },
        ["Dormitorio"] = new Edificio { mapa = "3erTercio", trozos = new[] { "TG_*" }, relleno = false, hundir = 0.11f },
        ["Hanok"] = new Edificio { mapa = "Varios", trozos = new[] { "Rel3_03*" }, relleno = false, hundir = 0.06f },
        ["Porton"] = new Edificio { mapa = "Varios", trozos = new[] { "P_dr", "P_piz" }, cerrado = false, hundir = 0f },
        ["Conserjeria"] = new Edificio { mapa = "../Edificios/Conserjeria", trozos = new[] { "*" }, hundir = 0.05f },
        ["Nave"] = new Edificio { mapa = "../Edificios/Nave_Mantenimiento", trozos = new[] { "*" }, hundir = 0.05f }
    };

    public static bool EsEdificio(string nombre) => Edificios.ContainsKey(nombre);

    // ---------- Un bloque en construccion ----------

    private class Obra
    {
        private const float Celda = 0.5f;
        private readonly GameObject _raiz;
        private readonly BloqueArcade _b;
        private readonly float _ancho, _fondo;
        private readonly int _nx, _nz;
        private readonly bool[,] _ocupado;
        private readonly AzarArcade _azar;

        public Obra(string nombre, bool doble, Vector3 pesos, Suelo suelo, float vegetacion, Uso uso = Uso.Normal)
        {
            _raiz = new GameObject("Bloque_" + nombre);
            _b = _raiz.AddComponent<BloqueArcade>();
            _b.doble = doble; _b.pesoPorNivel = pesos; _b.suelo = suelo; _b.vegetacion = vegetacion; _b.uso = uso;
            _ancho = doble ? PlanoArcade.Paso + PlanoArcade.Parcela : PlanoArcade.Parcela;
            _fondo = PlanoArcade.Parcela;
            _nx = Mathf.RoundToInt(_ancho / Celda); _nz = Mathf.RoundToInt(_fondo / Celda);
            _ocupado = new bool[_nx, _nz];
            int s = 17;
            foreach (char c in nombre) s = s * 31 + c;
            _azar = new AzarArcade(s);
        }

        private int IX(float x) => Mathf.FloorToInt((x + _ancho * 0.5f) / Celda);
        private int IZ(float z) => Mathf.FloorToInt((z + _fondo * 0.5f) / Celda);
        private Vector3 Centro(int i, int j) => new Vector3((i + 0.5f) * Celda - _ancho * 0.5f, 0f, (j + 0.5f) * Celda - _fondo * 0.5f);

        public Obra Edificio(string cual, float x, float z, int giro = 0)
        {
            var e = Edificios[cual];
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(e.mapa.StartsWith("..") ? Arte + e.mapa.Substring(3) + ".fbx" : Arte + "Mapa/Mapa_" + e.mapa + ".fbx");
            var grupo = new GameObject(cual);
            var partes = Copiar(modelo, grupo.transform, r => e.trozos.Any(t => t.EndsWith("*") ? r.name.StartsWith(t.TrimEnd('*')) : r.name.Normalize() == t.Normalize()));
            if (partes.Count == 0) { Debug.LogError("[Arcade] No encuentro " + cual); Object.DestroyImmediate(grupo); return this; }

            grupo.transform.localScale = Vector3.one * e.escala;
            Bounds b = Limites(partes);
            if (e.losa > 0f) partes.Add(Zocalo(partes, grupo.transform, b.min.y + e.losa * e.escala));
            foreach (Transform h in grupo.transform)
            {
                float mas = 0f;
                e.bajar?.TryGetValue(h.name, out mas);
                h.position -= new Vector3(b.center.x, b.min.y + e.hundir + mas, b.center.z);
            }
            grupo.transform.SetParent(_raiz.transform, false);
            grupo.transform.localRotation = Quaternion.Euler(0f, giro * 90f, 0f);
            grupo.transform.localPosition = new Vector3(x, 0f, z);

            var paredes = new bool[_nx, _nz];
            var techo = new bool[_nx, _nz];
            foreach (var r in partes)
            {
                if (e.cerrado) Rasterizar(r, techo, 2.1f, 7f);
                Solido(r);
                Rasterizar(r, paredes);
            }
            if (e.cerrado)
            {
                // Dentro = rodeado de paredes Y bajo techo (un porche con sacos no es dentro)
                var dentro = Interior(paredes);
                if (e.relleno)
                    for (int i = 0; i < _nx; i++) for (int j = 0; j < _nz; j++) dentro[i, j] &= techo[i, j];
                if (e.relleno)
                {
                    // Retirada medio metro de los huecos, para que no asome por las puertas
                    var libre = new bool[_nx, _nz];
                    for (int i = 0; i < _nx; i++) for (int j = 0; j < _nz; j++) libre[i, j] = !dentro[i, j] && !paredes[i, j];
                    libre = Engordar(libre, 1);
                    var oscuro = new bool[_nx, _nz];
                    for (int i = 0; i < _nx; i++) for (int j = 0; j < _nz; j++) oscuro[i, j] = dentro[i, j] && !libre[i, j];

                    // La oscuridad de dentro: se ve por puertas y ventanas y no deja pasar
                    foreach (var c in Cajas(oscuro))
                    {
                        if (Mathf.Min(c.width, c.height) < 1f) continue;
                        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        o.name = "Oscuro";
                        o.transform.SetParent(_raiz.transform, false);
                        o.transform.localPosition = new Vector3(c.center.x, e.alto * 0.5f - 0.2f, c.center.y);
                        o.transform.localScale = new Vector3(c.width, e.alto, c.height);
                        var mr = o.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = _mat["Oscuro"];
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                Sumar(dentro);
            }
            Sumar(paredes);
            return this;
        }

        // Lo que se ve es lo que se toca. Con cajas, un poste con crucetas o un carro eran muros
        // invisibles; calcular todas estas mallas al cargar cuesta unos 60 ms en un PC.
        private static void Solido(MeshRenderer r) => r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;

        // Un bloque de piedra debajo de la losa que hay a esa altura (las caras grandes: los escalones no)
        private static MeshRenderer Zocalo(List<MeshRenderer> partes, Transform padre, float altura)
        {
            Vector3 min = Vector3.one * 999f, max = -min;
            foreach (var r in partes)
            {
                var malla = r.GetComponent<MeshFilter>().sharedMesh;
                using (var datos = MeshUtility.AcquireReadOnlyMeshData(malla))
                using (var v = new Unity.Collections.NativeArray<Vector3>(malla.vertexCount, Unity.Collections.Allocator.Temp))
                {
                    datos[0].GetVertices(v);
                    for (int s = 0; s < datos[0].subMeshCount; s++)
                        using (var t = new Unity.Collections.NativeArray<int>(datos[0].GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp))
                        {
                            datos[0].GetIndices(t, s);
                            for (int k = 0; k + 2 < t.Length; k += 3)
                            {
                                Vector3 a = r.transform.TransformPoint(v[t[k]]), b = r.transform.TransformPoint(v[t[k + 1]]), c = r.transform.TransformPoint(v[t[k + 2]]);
                                if (Mathf.Abs(a.y - altura) > 0.03f || Mathf.Abs(b.y - altura) > 0.03f || Mathf.Abs(c.y - altura) > 0.03f) continue;
                                if (Vector3.Cross(b - a, c - a).magnitude < 20f) continue;
                                min = Vector3.Min(min, Vector3.Min(a, Vector3.Min(b, c))); max = Vector3.Max(max, Vector3.Max(a, Vector3.Max(b, c)));
                            }
                        }
                }
            }
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(o.GetComponent<Collider>());
            o.name = "Zocalo";
            const float Fondo = 2.5f, Metido = 0.06f;
            o.transform.position = new Vector3((min.x + max.x) * 0.5f, altura - Fondo * 0.5f, (min.z + max.z) * 0.5f);
            o.transform.localScale = new Vector3(max.x - min.x - 2f * Metido, Fondo, max.z - min.z - 2f * Metido);
            o.transform.SetParent(padre, true);
            var z = o.GetComponent<MeshRenderer>();
            z.sharedMaterial = _mat["Piedra"];
            return z;
        }

        /// <summary>Un objeto suelto (ruta dentro de Arte, sin .fbx). Los grandes estorban el paso.</summary>
        public Obra Pon(string ruta, float x, float z, float giro = 0f, float y = 0f)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Arte + ruta + ".fbx");
            if (modelo == null) { Debug.LogError("[Arcade] Falta " + ruta); return this; }
            var g = new GameObject(Path.GetFileName(ruta));
            var partes = Copiar(modelo, g.transform, r => true);
            Bounds b = Limites(partes);
            bool estorba = y + b.size.y > 0.35f;
            if (estorba) partes.ForEach(Solido);
            g.transform.SetParent(_raiz.transform, false);
            g.transform.localPosition = new Vector3(x, y - b.min.y - 0.02f, z);
            g.transform.localRotation = Quaternion.Euler(0f, giro, 0f);
            if (estorba)
            {
                var m = new bool[_nx, _nz];
                foreach (var r in partes) Rasterizar(r, m);
                Sumar(m);
            }
            return this;
        }

        private bool Hueco(float x, float z, float radio)
        {
            if (Mathf.Abs(x) + radio > _ancho * 0.5f - 3f || Mathf.Abs(z) + radio > _fondo * 0.5f - 3f) return false;
            for (int i = IX(x - radio); i <= IX(x + radio); i++)
                for (int j = IZ(z - radio); j <= IZ(z + radio); j++)
                    if (_ocupado[i, j]) return false;
            return true;
        }

        private static Vector3 Medio(string ruta)
        {
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(Arte + ruta + ".fbx");
            return m == null ? Vector3.one * 0.7f : Limites(m.GetComponentsInChildren<MeshRenderer>().ToList()).extents;
        }

        private static float Radio(string ruta) { Vector3 e = Medio(ruta); return new Vector2(e.x, e.z).magnitude; }

        /// <summary>Reparte n objetos por los sitios libres.</summary>
        public Obra Esparce(int n, params string[] rutas)
        {
            for (int k = 0; k < n; k++)
            {
                string ruta = rutas[_azar.Entero(0, rutas.Length)];
                float r = Radio(ruta) + 0.3f;
                for (int intento = 0; intento < 40; intento++)
                {
                    float x = _azar.Entre(-_ancho * 0.5f, _ancho * 0.5f), z = _azar.Entre(-_fondo * 0.5f, _fondo * 0.5f);
                    if (!Hueco(x, z, r)) continue;
                    Pon(ruta, x, z, _azar.Entre(0f, 360f));
                    break;
                }
            }
            return this;
        }

        /// <summary>Como Esparce, pero arrimados a lo que ya hay: paredes, vallas, montones.</summary>
        public Obra Arrima(int n, params string[] rutas)
        {
            for (int k = 0; k < n; k++)
            {
                string ruta = rutas[_azar.Entero(0, rutas.Length)];
                float r = Radio(ruta);
                for (int intento = 0; intento < 300; intento++)
                {
                    float x = _azar.Entre(-_ancho * 0.5f, _ancho * 0.5f), z = _azar.Entre(-_fondo * 0.5f, _fondo * 0.5f);
                    if (!Hueco(x, z, r + 0.1f) || Hueco(x, z, r + 0.8f)) continue;
                    if (Mathf.Abs(x) + r > _ancho * 0.5f - 3.8f || Mathf.Abs(z) + r > _fondo * 0.5f - 3.8f) continue;
                    Pon(ruta, x, z, _azar.Entero(0, 4) * 90f + _azar.Entre(-12f, 12f));
                    break;
                }
            }
            return this;
        }

        /// <summary>Un poste con una bombilla: de noche es lo que ensena el color del bloque.</summary>
        public Obra Farola(float x, float z, float giro = 0f)
        {
            Pon(P + "Poste", x, z, giro);
            var g = new GameObject("Bombilla");
            g.transform.SetParent(_raiz.transform, false);
            g.transform.localPosition = new Vector3(x, 4.7f, z) + Quaternion.Euler(0f, giro, 0f) * new Vector3(0f, 0f, -0.45f);
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.intensity = 14f;
            l.range = 17f;
            l.shadows = LightShadows.None;
            return this;
        }

        /// <summary>n objetos en linea desde (x, z), a cada paso (dx, dz); 'pisos' los apila.</summary>
        public Obra Fila(string ruta, int n, float x, float z, float dx, float dz, float giro = 0f, int pisos = 1)
        {
            float piso = Medio(ruta).y * 2f - 0.03f;   // cada uno descansa en el de abajo
            for (int k = 0; k < n; k++)
                for (int p = 0; p < pisos; p++)
                    Pon(ruta, x + dx * k, z + dz * k, giro + _azar.Entre(-4f, 4f), p * piso);
            return this;
        }

        public Obra Marca(string nombre, float x, float z)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(_raiz.transform, false);
            g.transform.localPosition = new Vector3(x, 0f, z);
            return this;
        }

        public BloqueArcade Terminar()
        {
            _b.obstaculos = Cajas(_ocupado).Select(c => new BloqueArcade.Caja
            {
                centro = new Vector3(c.center.x, 1.5f, c.center.y), tamano = new Vector3(c.width, 4f, c.height)
            }).ToArray();
            _b.libres = SitiosLibres();
            if (_b.libres.Length < 4) Debug.LogWarning("[Arcade] " + _raiz.name + " tiene pocos sitios libres: " + _b.libres.Length);

            // Un solo prefab ligero: solo referencias a las mallas de los FBX
            foreach (var t in _raiz.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            var guardado = PrefabUtility.SaveAsPrefabAsset(_raiz, Prefabs + _raiz.name + ".prefab");
            Object.DestroyImmediate(_raiz);
            return guardado.GetComponent<BloqueArcade>();
        }

        // ---- Modelos ----

        private static List<MeshRenderer> Copiar(GameObject modelo, Transform padre, System.Func<MeshRenderer, bool> vale)
        {
            var l = new List<MeshRenderer>();
            foreach (var r in modelo.GetComponentsInChildren<MeshRenderer>())
            {
                var malla = r.GetComponent<MeshFilter>().sharedMesh;
                if (malla == null || !vale(r)) continue;
                var o = new GameObject(r.name);
                o.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                o.transform.localScale = r.transform.lossyScale;
                o.transform.SetParent(padre, true);
                o.AddComponent<MeshFilter>().sharedMesh = malla;
                var n = o.AddComponent<MeshRenderer>();
                n.sharedMaterials = r.sharedMaterials.Select(Material).ToArray();
                l.Add(n);
            }
            return l;
        }

        private static Bounds Limites(List<MeshRenderer> l)
        {
            Bounds b = l[0].bounds;
            foreach (var r in l) b.Encapsulate(r.bounds);
            return b;
        }

        // ---- Que estorba el paso: la geometria entre la rodilla y la cabeza ----

        private void Rasterizar(MeshRenderer r, bool[,] m, float bajo = 0.4f, float alto = 1.9f)
        {
            if (r.bounds.min.y > alto || r.bounds.max.y < bajo) return;
            var malla = r.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 a = r.transform.localToWorldMatrix;
            using (var datos = MeshUtility.AcquireReadOnlyMeshData(malla))
            using (var v = new Unity.Collections.NativeArray<Vector3>(malla.vertexCount, Unity.Collections.Allocator.Temp))
            {
                datos[0].GetVertices(v);
                for (int s = 0; s < datos[0].subMeshCount; s++)
                    using (var t = new Unity.Collections.NativeArray<int>(datos[0].GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp))
                    {
                        datos[0].GetIndices(t, s);
                        for (int k = 0; k + 2 < t.Length; k += 3)
                        {
                            Vector3 p = a.MultiplyPoint3x4(v[t[k]]), q = a.MultiplyPoint3x4(v[t[k + 1]]), w = a.MultiplyPoint3x4(v[t[k + 2]]);
                            if (Mathf.Min(p.y, Mathf.Min(q.y, w.y)) > alto || Mathf.Max(p.y, Mathf.Max(q.y, w.y)) < bajo) continue;
                            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((q - p).magnitude, Mathf.Max((w - p).magnitude, (w - q).magnitude)) / 0.22f), 1, 260);
                            for (int i = 0; i <= n; i++)
                                for (int j = 0; j <= n - i; j++)
                                {
                                    Vector3 x = p + (q - p) * ((float)i / n) + (w - p) * ((float)j / n);
                                    if (x.y < bajo || x.y > alto) continue;
                                    int cx = IX(x.x), cz = IZ(x.z);
                                    if (cx >= 0 && cz >= 0 && cx < _nx && cz < _nz) m[cx, cz] = true;
                                }
                        }
                    }
            }
        }

        private void Sumar(bool[,] m)
        {
            for (int i = 0; i < _nx; i++) for (int j = 0; j < _nz; j++) _ocupado[i, j] |= m[i, j];
        }

        private bool[,] Engordar(bool[,] m, int celdas)
        {
            var r = new bool[_nx, _nz];
            for (int i = 0; i < _nx; i++)
                for (int j = 0; j < _nz; j++)
                    if (m[i, j])
                        for (int a = Mathf.Max(0, i - celdas); a <= Mathf.Min(_nx - 1, i + celdas); a++)
                            for (int b = Mathf.Max(0, j - celdas); b <= Mathf.Min(_nz - 1, j + celdas); b++) r[a, b] = true;
            return r;
        }

        // A que celdas se llega desde el borde sin pisar las bloqueadas
        private bool[,] Inundar(bool[,] bloqueado)
        {
            var r = new bool[_nx, _nz];
            var cola = new Queue<(int, int)>();
            void Meter(int i, int j)
            {
                if (i < 0 || j < 0 || i >= _nx || j >= _nz || r[i, j] || bloqueado[i, j]) return;
                r[i, j] = true;
                cola.Enqueue((i, j));
            }
            for (int i = 0; i < _nx; i++) { Meter(i, 0); Meter(i, _nz - 1); }
            for (int j = 0; j < _nz; j++) { Meter(0, j); Meter(_nx - 1, j); }
            while (cola.Count > 0)
            {
                var (i, j) = cola.Dequeue();
                Meter(i + 1, j); Meter(i - 1, j); Meter(i, j + 1); Meter(i, j - 1);
            }
            return r;
        }

        // Lo de dentro de las paredes, dando por cerrados los huecos de hasta 2 m (puertas)
        private bool[,] Interior(bool[,] paredes)
        {
            var fuera = Engordar(Inundar(Engordar(paredes, 2)), 2);
            var r = new bool[_nx, _nz];
            for (int i = 1; i < _nx - 1; i++)
                for (int j = 1; j < _nz - 1; j++) r[i, j] = !paredes[i, j] && !fuera[i, j];
            return r;
        }

        // Las celdas marcadas, juntas en los menos rectangulos posibles
        private List<Rect> Cajas(bool[,] m)
        {
            var hecho = new bool[_nx, _nz];
            var l = new List<Rect>();
            for (int j = 0; j < _nz; j++)
                for (int i = 0; i < _nx; i++)
                {
                    if (!m[i, j] || hecho[i, j]) continue;
                    int a = i;
                    while (a + 1 < _nx && m[a + 1, j] && !hecho[a + 1, j]) a++;
                    int b = j;
                    while (b + 1 < _nz && Enumerable.Range(i, a - i + 1).All(x => m[x, b + 1] && !hecho[x, b + 1])) b++;
                    for (int x = i; x <= a; x++) for (int z = j; z <= b; z++) hecho[x, z] = true;
                    l.Add(new Rect(i * Celda - _ancho * 0.5f, j * Celda - _fondo * 0.5f, (a - i + 1) * Celda, (b - j + 1) * Celda));
                }
            return l;
        }

        // Puntos con sitio alrededor y a los que se llega desde la calle, bien repartidos
        private Vector3[] SitiosLibres()
        {
            var alcanzable = Inundar(Engordar(_ocupado, 2));
            var candidatos = new List<Vector3>();
            for (int i = 7; i < _nx - 7; i++) for (int j = 7; j < _nz - 7; j++) if (alcanzable[i, j]) candidatos.Add(Centro(i, j));
            var l = new List<Vector3>();
            if (candidatos.Count == 0) return l.ToArray();
            l.Add(candidatos[_azar.Entero(0, candidatos.Count)]);
            while (l.Count < 12)
            {
                Vector3 mejor = candidatos[0];
                float lejos = 0f;
                foreach (var c in candidatos)
                {
                    float d = l.Min(p => (p - c).sqrMagnitude);
                    if (d > lejos) { lejos = d; mejor = c; }
                }
                if (lejos < 9f) break;
                l.Add(mejor);
            }
            return l.ToArray();
        }
    }

    // ---------- Las recetas ----------
    // Pesos (urbano, pueblo, militar): cuanto sale cada bloque en el nivel 1, 2 y 3.

    private const string P = "Props/", V = "Vehiculos/", A = "Props/Interiores/Almacen/", M = "Props/Interiores/Militar/", E = "Props/Epoca/", T = "Props/Interiores/Publico/", H = "Props/Interiores/Hospital/";

    private static readonly string[] Trastos = { A + "Cajas_Madera_Pila", A + "Palet", P + "Bidon", A + "Escombros_Monton", P + "Rueda_Camion", A + "Ladrillos_Pila", A + "Barril_Madera", P + "Cubo" };
    private static readonly string[] Pueblo = { P + "Onggi", P + "Onggi", P + "Saco_Arpillera", P + "Cesta_Mimbre", A + "Lena_Pila", P + "Jige", P + "Cajon_Fruta", P + "Cubo", E + "Pala_Trinchera" };
    private static readonly string[] Militar = { M + "Cajas_Municion_Pila", M + "Bidon_200", M + "Bidon_Tumbado", M + "Parapeto_Sacos", P + "Sacos_Terreros", P + "Caja_Suministros", E + "Jerrican", M + "Carrete_Cable" };
    private static readonly string[] Chatarra = { V + "Camion_Militar_Abandonado", V + "Jeep_Willys_Abandonado", V + "Sibal_Abandonado", V + "Moto_Sidecar_Abandonada", V + "Triciclo_Reparto_Abandonado" };

    // Las cajas que se ven en el alijo (lo que se coge lo pone el servidor alrededor)
    private static GameObject CrearAlijo()
    {
        var raiz = new GameObject("Alijo");
        void Poner(string ruta, float x, float y, float z, float giro)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Arte + ruta + ".fbx"), raiz.transform);
            g.transform.localPosition = new Vector3(x, y, z);
            g.transform.localRotation = Quaternion.Euler(0f, giro, 0f) * g.transform.localRotation;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(Material).ToArray();
        }
        Poner(M + "Cajas_Municion_Pila", 0f, 0f, 0.12f, 12f);
        Poner(P + "Caja_Suministros", 0f, 0f, -0.3f, -8f);
        var c = raiz.AddComponent<BoxCollider>();
        c.center = new Vector3(0f, 0.3f, -0.05f); c.size = new Vector3(0.65f, 0.6f, 0.85f);
        var guardado = PrefabUtility.SaveAsPrefabAsset(raiz, Prefabs + "Alijo.prefab");
        Object.DestroyImmediate(raiz);
        return guardado;
    }

    private static BloqueArcade[] Recetas()
    {
        var l = new List<BloqueArcade>();
        void Listo(Obra o) => l.Add(o.Terminar());

        // --- Dobles ---
        Listo(new Obra("Comisaria", true, new Vector3(3f, 0.3f, 1f), Suelo.Asfalto, 0.05f).Edificio("Comisaria", 0f, 0f, 1).Farola(-24f, 13f, 180f).Farola(28f, -12f)
            .Esparce(3, Chatarra).Arrima(9, Trastos).Esparce(6, Militar));
        Listo(new Obra("Viviendas", true, new Vector3(3f, 0.8f, 0f), Suelo.Tierra, 0.2f).Edificio("Viviendas", -14f, 1f).Edificio("Garita", 26f, 8f).Farola(8f, -12f).Farola(-13f, 3f)
            .Esparce(2, Chatarra).Esparce(2, P + "Poste", P + "Bicicleta").Arrima(14, Trastos).Esparce(5, Pueblo));
        Listo(new Obra("Ruinas", true, new Vector3(1.5f, 1.2f, 1.2f), Suelo.Tierra, 0.25f).Edificio("RuinaA", -17f, 0f).Edificio("RuinaB", 22f, 0f).Farola(5.5f, -13f)
            .Esparce(1, Chatarra).Arrima(12, Trastos));
        Listo(new Obra("Mercado", true, new Vector3(1f, 3f, 0f), Suelo.Tierra, 0.1f).Edificio("Mercado", 0f, 5f, 1).Farola(-5f, -13f).Farola(20f, -13f)
            .Pon(P + "Puesto_Mercadillo", -20f, -9f, 180f).Pon(P + "Puesto_Mercadillo", -12f, -10f, 175f).Pon(P + "Puesto_Mercadillo", 3f, -9f, 184f).Pon(P + "Puesto_Mercadillo", 14f, -10f, 180f)
            .Pon(P + "Carro_Mano", 24f, -8f, 40f).Arrima(18, Pueblo).Arrima(6, T + "Cajas_Fruta_Pila", T + "Tinaja_Tienda"));
        Listo(new Obra("Aldea", true, new Vector3(0f, 3f, 0f), Suelo.Tierra, 0.3f).Edificio("Casona", -22f, 0f).Edificio("Hanok", 16f, 8f).Edificio("Hanok", 14f, -9f, 2).Farola(-4f, -8f)
            .Pon(E + "Pozo", -3f, 0f, 20f).Pon(P + "Carro_Mano", 1f, 6f, 70f).Arrima(16, Pueblo).Esparce(6, Pueblo));
        Listo(new Obra("Campamento", true, new Vector3(0f, 0f, 3f), Suelo.Tierra, 0.1f).Edificio("Tropa", -30f, 0f).Edificio("Comedor", -13f, 0f).Edificio("Montaje", 9f, 0f).Farola(-3f, -14f).Farola(21f, 12f)
            .Pon(V + "Camion_Militar", 28f, -7f, 80f).Pon(V + "Jeep_Willys", 28f, 6f, 15f).Arrima(16, Militar).Esparce(6, Militar));

        // Una columna que no llego: dos filas de vehiculos atravesados en la carretera
        Listo(new Obra("Convoy", true, new Vector3(1.5f, 1.2f, 2f), Suelo.Asfalto, 0.12f)
            .Pon(V + "Jeep_Willys_Abandonado", -31f, 1f, 12f).Pon(V + "Camion_Militar_Abandonado", -22f, -1f, -8f).Pon(V + "Camion_Militar", -11f, 1.5f, 22f)
            .Pon(V + "Sibal_Abandonado", -2f, -4f, 75f).Pon(V + "Camion_Militar_Abandonado", 7f, 0.5f, -14f).Pon(V + "Moto_Sidecar_Abandonada", 14f, 5f, 130f)
            .Pon(V + "Camion_Militar_Abandonado", 21f, -1f, 6f).Pon(V + "Jeep_Willys", 31f, 3f, 200f).Pon(V + "Triciclo_Reparto_Abandonado", 0f, 7f, 160f)
            .Fila(P + "Sacos_Terreros", 4, -30f, 9f, 1.7f, 0.1f, 0f, 2).Fila(P + "Sacos_Terreros", 4, 20f, -9f, 1.7f, -0.1f, 0f, 2)
            .Farola(-17f, 11f, 180f).Farola(16f, 11f, 180f).Farola(0f, -12f)
            .Arrima(12, Militar).Arrima(8, P + "Maleta", A + "Maletas_Pila", A + "Maleta_Vieja", P + "Rueda_Camion").Esparce(6, P + "Maleta", A + "Trapos_Suelo", A + "Cajas_Madera_Pila"));

        // --- Urbanos ---
        Listo(new Obra("ControlPolicial", false, new Vector3(2.5f, 0.6f, 0.8f), Suelo.Asfalto, 0.08f).Edificio("Garita", 10f, 8f)
            .Pon(V + "Sibal", -5f, 1f, 35f).Pon(V + "Sibal_Abandonado", 1f, -2f, 145f).Pon(V + "Moto_Sidecar", 6f, 1f, 70f)
            .Fila(P + "Sacos_Terreros", 4, -13f, 0f, 1.7f, 0f, 0f, 2).Fila(P + "Sacos_Terreros", 3, 8.5f, -1f, 1.7f, 0f, 0f, 2)
            .Pon(P + "Letrero", -9f, -4f, 170f).Fila(P + "Bidon", 4, -3f, 6f, 1.6f, 0.4f).Farola(-3f, 10f, 180f).Farola(4f, -9f)
            .Arrima(8, Trastos).Esparce(3, P + "Maleta", P + "Bicicleta", A + "Papeles_Suelo"));
        Listo(new Obra("EnObras", false, new Vector3(2.5f, 1f, 0.5f), Suelo.Tierra, 0.08f).Edificio("Barracon", 0f, 3f, 1)
            .Fila(A + "Ladrillos_Pila", 5, -13f, -9f, 0.8f, 0f).Fila(A + "Ladrillos_Pila", 5, -13f, -8f, 0.8f, 0f).Fila(A + "Saco_Cemento", 4, -8f, -9f, 1.1f, 0f)
            .Pon(A + "Escalera_Tijera", -6f, -5f, 40f).Pon(P + "Carretilla", 3f, -10f, 110f).Pon(A + "Banco_Trabajo", 8f, -10f, 5f).Pon(V + "Triciclo_Reparto", 12f, -8f, 60f)
            .Farola(-2f, -12f).Arrima(12, A + "Escombros_Monton", A + "Ladrillos_Pila", A + "Palet", P + "Cubo", A + "Barril_Madera", A + "Tablones_Clavados").Esparce(5, A + "Escombros_Monton", A + "Palet", A + "Cascotes"));
        Listo(new Obra("PatioCarga", false, new Vector3(2.5f, 0.4f, 1.2f), Suelo.Asfalto, 0.05f).Edificio("Nave", 2f, 8f)
            .Pon(V + "Camion_Militar", -10f, -2f, 95f)
            .Fila(A + "Cajas_Madera_Pila", 5, -4f, -5f, 0.75f, 0f, 0f, 2).Fila(A + "Cajas_Madera_Pila", 5, 3f, -5f, 0.75f, 0f, 0f, 2).Fila(A + "Cajas_Madera_Pila", 4, 10f, -5f, 0.75f, 0f, 0f, 2)
            .Fila(P + "Bidon", 5, -4f, -11f, 0.75f, 0f).Fila(A + "Barril_Madera", 6, 4f, -11f, 0.65f, 0f).Fila(A + "Palet", 1, 11f, -11f, 0f, 0f, 10f, 5)
            .Farola(0f, -8f).Arrima(10, Trastos).Esparce(4, A + "Palet", A + "Carretilla_Taller"));

        Listo(new Obra("Gasolinera", false, new Vector3(3f, 0.8f, 0.4f), Suelo.Asfalto, 0.05f).Edificio("Gasolinera", 0f, 2f)
            .Pon(V + "Sibal", 11f, -10f, 100f).Farola(-12f, -12f).Arrima(8, Trastos));
        Listo(new Obra("RuinaLadrillo", false, new Vector3(2f, 1f, 1f), Suelo.Tierra, 0.25f).Edificio("RuinaB", 0f, 0f)
            .Esparce(1, Chatarra).Arrima(8, Trastos));
        Listo(new Obra("Almacen", false, new Vector3(2.5f, 0.8f, 1.2f), Suelo.Asfalto, 0.05f).Edificio("Almacen", 0f, 4f).Farola(3f, -13f)
            .Pon(V + "Triciclo_Reparto", -9f, -10f, 75f).Arrima(12, Trastos).Esparce(4, A + "Palet", A + "Cajas_Madera_Pila"));
        Listo(new Obra("Talleres", false, new Vector3(2.5f, 0.5f, 0.6f), Suelo.Asfalto, 0.05f).Edificio("Conserjeria", 0f, 9f).Edificio("Nave", 0f, -8f).Farola(12f, 0.5f)
            .Esparce(2, V + "Moto_Sidecar", P + "Carretilla", P + "Bicicleta").Arrima(12, Trastos));
        Listo(new Obra("Desguace", false, new Vector3(2f, 0.8f, 1.5f), Suelo.Tierra, 0.12f)
            .Pon(V + "Camion_Militar_Abandonado", -8f, 6f, 25f).Pon(V + "Sibal_Abandonado", 4f, 9f, 110f).Pon(V + "Jeep_Willys_Abandonado", 8f, -2f, 60f).Pon(V + "Triciclo_Reparto_Abandonado", -5f, -7f, 200f).Pon(V + "Sibal_Abandonado", 3f, -10f, 15f).Farola(0f, 1f)
            .Arrima(14, Trastos).Esparce(8, P + "Rueda_Camion", P + "Rueda_Carro", P + "Bidon"));

        // --- De pueblo ---
        Listo(new Obra("Tinajas", false, new Vector3(0.5f, 3f, 0.2f), Suelo.Tierra, 0.25f).Edificio("Hanok", 0f, 9f)
            .Fila(P + "Onggi", 6, -6f, -3f, 1.1f, 0f).Fila(P + "Onggi", 6, -6f, -4.2f, 1.1f, 0f).Fila(T + "Tinaja_Tienda", 6, -6f, -5.4f, 1.1f, 0f).Fila(P + "Onggi", 4, 4f, -4f, 0f, -1.1f).Fila(P + "Onggi", 4, 5.2f, -4f, 0f, -1.1f)
            .Pon(P + "Bomba_Agua", -10f, -2f, 30f).Pon(P + "Soban", 9f, -2f, 20f).Pon(P + "Estera", 10f, -4f, 70f).Farola(-1f, -9f)
            .Arrima(10, Pueblo).Esparce(3, P + "Cesta_Mimbre", P + "Palangana", P + "Jige"));
        Listo(new Obra("Lenera", false, new Vector3(0.8f, 2.5f, 0.8f), Suelo.Hierba, 0.6f)
            .Fila(A + "Lena_Pila", 7, -8f, 5f, 0.8f, 0f, 0f, 3).Fila(A + "Lena_Pila", 7, 2f, 5f, 0.8f, 0f, 0f, 3).Fila(A + "Lena_Pila", 6, -9f, -4f, 0f, 0.8f, 90f, 2).Fila(A + "Lena_Pila", 6, 9f, -5f, 0f, 0.8f, 90f, 3)
            .Pon(P + "Carro_Mano", 0f, 0f, 25f).Pon(A + "Banco_Trabajo", -3f, -6f, 15f).Pon(P + "Jige", 4f, -2f, 200f).Farola(2f, -8f)
            .Esparce(6, A + "Lena_Pila", A + "Barril_Madera", P + "Cubo"));
        Listo(new Obra("MercadilloArrasado", false, new Vector3(1.6f, 2.2f, 0.5f), Suelo.Tierra, 0.15f)
            .Pon(P + "Puesto_Mercadillo", -9f, 5f, 25f).Pon(P + "Puesto_Mercadillo", -2f, 8f, -40f).Pon(P + "Puesto_Mercadillo", 6f, 4f, 70f).Pon(P + "Puesto_Mercadillo", -6f, -4f, 130f).Pon(P + "Puesto_Mercadillo", 9f, -6f, 200f)
            .Pon(V + "Triciclo_Reparto_Abandonado", 1f, -1f, 50f).Pon(V + "Sibal_Abandonado", -1f, -10f, 100f)
            .Farola(3f, 11f, 180f).Arrima(14, A + "Mesa_Volcada", A + "Cubo_Volcado", T + "Cajas_Fruta_Pila", A + "Escombros_Monton", T + "Caja_Fruta", P + "Rueda_Carro")
            .Esparce(14, A + "Mesa_Volcada", A + "Silla_Rota", A + "Trapos_Suelo", T + "Cesta_Genero", A + "Cristales_Rotos", P + "Maleta"));
        Listo(new Obra("Casona", false, new Vector3(0.3f, 3f, 0f), Suelo.Hierba, 0.4f).Edificio("Casona", 0f, 0f).Farola(14f, 2f, 90f)
            .Arrima(10, Pueblo));
        Listo(new Obra("Hanok", false, new Vector3(0.2f, 3f, 0.2f), Suelo.Tierra, 0.3f).Edificio("Hanok", 0f, 8f).Edificio("Hanok", 0f, -9f, 2).Farola(-13.5f, 0f)
            .Pon(P + "Carro_Mano", 13f, 0f, 80f).Arrima(14, Pueblo));
        Listo(new Obra("Puestos", false, new Vector3(1.5f, 2.5f, 0f), Suelo.Tierra, 0.1f)
            .Pon(P + "Puesto_Mercadillo", -9f, 6f, 0f).Pon(P + "Puesto_Mercadillo", -3f, 6.5f, 4f).Pon(P + "Puesto_Mercadillo", 4f, 6f, -5f).Pon(P + "Puesto_Mercadillo", 10f, 6f, 0f)
            .Pon(P + "Puesto_Mercadillo", -8f, -5f, 180f).Pon(P + "Puesto_Mercadillo", 0f, -6f, 176f).Pon(P + "Puesto_Mercadillo", 7f, -5f, 184f)
            .Farola(1f, 0.5f).Arrima(20, Pueblo).Arrima(6, T + "Cajas_Fruta_Pila", T + "Cesta_Genero_Llena"));
        Listo(new Obra("Huerto", false, new Vector3(0.2f, 2f, 0.2f), Suelo.Hierba, 0.45f)
            .Pon(E + "Pozo", 2f, 1f, 30f).Farola(-6f, -7f).Pon(P + "Carretilla", -4f, 4f, 60f).Pon(P + "Carro_Mano", 7f, -5f, 120f).Arrima(6, Pueblo).Esparce(8, Pueblo));

        // --- Militares ---
        Listo(new Obra("Control", false, new Vector3(0.5f, 0f, 3f), Suelo.Asfalto, 0.05f).Edificio("Control", 0f, 0f).Farola(-12f, 4f)
            .Pon(V + "Jeep_Willys", 10f, 6f, 95f).Arrima(12, Militar).Esparce(4, Militar));
        Listo(new Obra("Cuartel", false, new Vector3(0f, 0f, 3f), Suelo.Tierra, 0.12f).Edificio("Cuartel", 0f, 2f).Farola(5f, -13f)
            .Pon(V + "Moto_Sidecar", -9f, -11f, 70f).Arrima(12, Militar));
        Listo(new Obra("Tiendas", false, new Vector3(0f, 0.2f, 3f), Suelo.Tierra, 0.15f).Edificio("Tiendas", -6f, 3f).Edificio("Dormitorio", 9f, 3f).Farola(1f, -9f)
            .Arrima(14, Militar).Esparce(3, M + "Radio_Campana", M + "Cajas_Municion_Pila"));
        Listo(new Obra("Barracon", false, new Vector3(0f, 0f, 2.5f), Suelo.Tierra, 0.1f).Edificio("Barracon", -7f, 0f).Edificio("Banos", 8f, 7f, 1).Farola(1.5f, -13f)
            .Pon(V + "Camion_Militar", 7f, -7f, 85f).Arrima(12, Militar));
        Listo(new Obra("Comedor", false, new Vector3(0f, 0f, 2f), Suelo.Tierra, 0.1f).Edificio("Comedor", -4f, 0f).Farola(9f, -9f)
            .Pon(V + "Jeep_Willys_Abandonado", 10f, 5f, 30f).Arrima(12, Militar));
        Listo(new Obra("Garita", false, new Vector3(1f, 0.3f, 1.5f), Suelo.Tierra, 0.35f).Edificio("Garita", -4f, 3f).Farola(6f, -5f)
            .Esparce(1, Chatarra).Arrima(8, Militar));

        // Trincheras: tres lineas de sacos con pasos que no coinciden
        Listo(new Obra("Trincheras", false, new Vector3(0.4f, 0.8f, 2.5f), Suelo.Tierra, 0.15f)
            .Fila(P + "Sacos_Terreros", 6, -13f, 8f, 1.6f, 0.15f, 0f, 3).Fila(P + "Sacos_Terreros", 5, 3f, 8f, 1.6f, -0.2f, 0f, 3)
            .Fila(P + "Sacos_Terreros", 4, -10f, 0f, 1.6f, -0.15f, 0f, 3).Fila(P + "Sacos_Terreros", 6, -0.5f, 0f, 1.6f, 0.15f, 0f, 3)
            .Fila(P + "Sacos_Terreros", 7, -13f, -8f, 1.6f, 0.1f, 0f, 3).Fila(P + "Sacos_Terreros", 3, 5f, -8f, 1.6f, 0f, 0f, 3)
            .Pon(M + "Mesa_Mapas", -5f, 4f, 10f).Pon(M + "Radio_Campana", -3f, 4.2f, 170f).Farola(1f, 4f).Farola(-8f, -4f)
            .Arrima(14, Militar).Esparce(4, M + "Caja_Municion_Abierta", E + "Pala_Trinchera", M + "Cajas_Municion_Pila"));
        Listo(new Obra("Polvorin", false, new Vector3(0.6f, 0f, 2.5f), Suelo.Tierra, 0.08f).Edificio("Garita", 10f, 9f)
            .Fila(M + "Cajas_Municion_Pila", 6, -9f, 4f, 0.75f, 0f, 0f, 2).Fila(M + "Cajas_Municion_Pila", 6, -9f, 0f, 0.75f, 0f, 0f, 2).Fila(M + "Cajas_Municion_Pila", 6, -9f, -4f, 0.75f, 0f, 0f, 2)
            .Fila(M + "Bidon_200", 5, 1f, 4f, 0.75f, 0f).Fila(M + "Bidon_200", 5, 1f, 3.2f, 0.75f, 0f).Fila(P + "Caja_Suministros", 5, 1f, -1f, 0.8f, 0f, 0f, 2)
            .Fila(P + "Sacos_Terreros", 8, -11f, -9f, 1.6f, 0f, 0f, 2).Fila(P + "Sacos_Terreros", 6, -13f, -6f, 0f, 1.6f, 90f, 2)
            .Pon(V + "Camion_Militar", 9f, -3f, 85f).Farola(-1f, 8f, 180f).Farola(4f, -6f).Arrima(8, Militar));
        Listo(new Obra("Hospital", false, new Vector3(0.6f, 0.6f, 2.5f), Suelo.Tierra, 0.12f).Edificio("Dormitorio", -7f, 5f)
            .Fila(H + "Cama_Hospital", 4, 3f, 7f, 2.4f, 0f, 0f).Fila(H + "Biombo_Hospital", 3, 4.2f, 3.5f, 2.6f, 0f, 0f)
            .Pon(H + "Camilla_Ruedas", 2f, -2f, 35f).Pon(H + "Camilla_Ruedas", 7f, -3f, 100f).Pon(H + "Carro_Curas", 4.5f, -0.5f, 10f).Pon(H + "Pie_Suero", 5.2f, 5.5f).Pon(H + "Pie_Suero", 10f, 5.5f).Pon(H + "Silla_Ruedas", -1f, -6f, 210f)
            .Pon(H + "Mesa_Instrumental", 1.5f, 4f).Pon(V + "Jeep_Willys", -8f, -9f, 80f).Farola(0f, 11f, 180f).Farola(6f, -8f)
            .Arrima(10, M + "Cajas_Raciones", P + "Caja_Suministros", H + "Cubo_Pedal", M + "Manta_Enrollada", H + "Bombona_Oxigeno").Esparce(4, A + "Trapos_Suelo", M + "Bidon_Tumbado"));

        // --- Campo ---
        Listo(new Obra("Claro", false, new Vector3(1.2f, 2f, 1.5f), Suelo.Hierba, 1f).Esparce(3, A + "Lena_Pila", P + "Rueda_Carro", P + "Maleta"));

        // --- Inicio y salida ---
        Listo(new Obra("Inicio", false, Vector3.one, Suelo.Tierra, 0.25f, Uso.Inicio)
            .Pon(V + "Camion_Militar", -8f, 7f, 30f).Pon(P + "Letrero", 9f, 9f, 200f).Farola(0f, 10f).Pon(M + "Parapeto_Sacos", 9f, -7f, 60f).Pon(M + "Parapeto_Sacos", 7f, -9f, 20f)
            .Arrima(8, Militar));
        Listo(new Obra("Salida", false, Vector3.one, Suelo.Tierra, 0.15f, Uso.Salida).Edificio("Porton", 0f, 6f, 1)
            .Pon(P + "Sacos_Terreros", -5.2f, 6f).Pon(P + "Sacos_Terreros", -7f, 6.1f, 4f).Pon(P + "Sacos_Terreros", 5.2f, 6f).Pon(P + "Sacos_Terreros", 7f, 6.1f, -4f)
            .Farola(-9f, 7f).Farola(9f, 7f).Pon(V + "Jeep_Willys", 10f, -4f, 200f).Marca("Salida", 0f, 3f).Arrima(6, Militar));
        return l.ToArray();
    }

    // ---------- Montar en la escena ----------

    [MenuItem("Posuying/Arcade/Poner el modo en la escena Mapa")]
    public static void Montar()
    {
        var m = Object.FindFirstObjectByType<MatchManager>();
        if (m == null) { Debug.LogError("[Arcade] Abre la escena Mapa"); return; }
        if (m.GetComponent<ModoArcade>() != null) return;
        Undo.AddComponent<ModoArcade>(m.gameObject);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
    }
}
