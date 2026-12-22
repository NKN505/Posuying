using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Texturas del mapa de Historia. PROVISIONAL: se cambiaran por las propias.
//
// Los FBX del mapa no traen UV ni texturas, pero sus materiales se llaman por lo que
// son (04_Rel_Ladrillo, 46_Csl_Teja...). Aqui se crea un material por cada nombre en
// Arte/Mapa/Materiales y se enlaza desde el FBX. No se mueve nada del mapa.
//
// PARA SUSTITUIRLAS: basta con cambiar esos materiales (o su shader). "Aplicar" no
// toca los que ya existen, asi que no pisa lo que se haya hecho a mano.
// "Quitar" deja el mapa con los colores lisos del FBX.
public static class TexturizarHistoria
{
    private const string Menu = "Posuying/Mapa de Historia/";
    private const string Mapa = "Assets/_Posuying/Arte/Mapa/";
    private const string Materiales = Mapa + "Materiales/";
    private const string Texturas = "Assets/_Posuying/Arte/Arcade/Texturas/";
    private const string Mascara = Materiales + "Suelo_Zonas.png";
    private const string Puertas = "Assets/_Posuying/Puertas/Originales/";

    private static readonly string[] Modelos =
    {
        Mapa + "Mapa_1erTercio.fbx", Mapa + "Mapa_2doTercio.fbx", Mapa + "Mapa_3erTercio.fbx", Mapa + "Mapa_Varios.fbx",
        Puertas + "PuertaMadera.fbx", Puertas + "PuertaMaderaDoble.fbx", Puertas + "PuertaMaderaDobleExterior.fbx",
        Puertas + "PuertaMetal.fbx", Puertas + "PuertaRejas.fbx"
    };

    // Mallas que venian sin material en el FBX: a estas se les pone en la escena
    private static readonly (string objeto, string material)[] SinMaterial =
    {
        ("Garita", "00_Garita"), ("Plano", "00_Patio_Hotel"), ("Bloqueo", "00_Bloqueo")
    };

    private struct Tipo
    {
        public string textura; public float escala, brillo, metal, relieve;
        public Tipo(string t, float e, float b = 0.12f, float m = 0f, float r = 1f) { textura = t; escala = e; brillo = b; metal = m; relieve = r; }
    }

    private static readonly Tipo
        Yeso = new Tipo("Yeso", 0.4f), Hormigon = new Tipo("Hormigon", 0.35f), Piedra = new Tipo("Piedra", 0.4f),
        Ladrillo = new Tipo("Ladrillo", 0.6f), Madera = new Tipo("Madera", 0.55f), Tabla = new Tipo("Madera", 0.7f),
        Teja = new Tipo("Teja", 0.8f, 0.25f), Paja = new Tipo("Paja", 0.6f, 0.05f), Chapa = new Tipo("Chapa", 0.35f, 0.3f, 0.3f),
        Metal = new Tipo("Metal", 0.6f, 0.35f, 0.4f), Pintado = new Tipo("Metal", 0.6f, 0.25f, 0.1f, 0.6f),
        Tela = new Tipo("Tela", 0.9f, 0.05f), Tierra = new Tipo("Tierra", 0.35f, 0.05f), Hierba = new Tipo("Hierba", 0.35f, 0.05f),
        Roca = new Tipo("Roca", 0.28f, 0.1f), Asfalto = new Tipo("Asfalto", 0.3f, 0.25f), Rotulo = new Tipo("Yeso", 0.6f, 0.2f, 0f, 0.4f);

    // Se deja liso lo que no gana con textura: plantas, agua, cristal, luces, huecos negros
    private static readonly string[] Lisos =
    {
        "Luz_", "Hueco", "Agua", "Vidrio", "Laton", "Fronda", "Pino", "Arbusto", "Bambu", "Flor", "Corteza", "Sanit", "aZUL"
    };

    // Lo primero que coincide manda
    private static readonly (string trozo, Tipo tipo)[] Tabla_ =
    {
        ("Ladrillo", Ladrillo), ("Teja", Teja), ("Caballete", Teja), ("Remate", Teja), ("Paja", Paja),
        ("Chapa", Chapa), ("Cubierta", Chapa), ("Marquesina", Chapa),
        ("Lona", Tela), ("Saco", Tela), ("Genero", Tela),
        ("Puesto", Tabla), ("Tablero", Tabla), ("Tabla", Tabla), ("Alero", Madera), ("Madera", Madera), ("Mueble", Madera), ("Mobiliario", Madera), ("Carga", Madera),
        ("Rotulo", Rotulo), ("Surtidor", Pintado), ("Gaso_Props", Pintado), ("Caja", Pintado), ("MetalPintado", Pintado), ("Verdin", Pintado),
        ("Escombro", Hormigon), ("Hosp_Zocalo", Hormigon), ("Piedra", Piedra), ("Zocalo", Piedra),
        ("Asfalto", Asfalto), ("Tierra", Tierra), ("Roca", Roca), ("Musgo", Hierba), ("Seco", Hierba), ("Nat_Hierba", Hierba),
        ("Tapial", Yeso), ("Barro", Yeso), ("Enlucido", Yeso), ("Muro", Yeso), ("Tabique", Yeso), ("Planta", Yeso), ("Estructura", Yeso), ("Corredor", Yeso), ("Ondol", Yeso), ("Garita", Yeso),
        ("Hormigon", Hormigon), ("Forjado", Hormigon), ("Escalera", Hormigon), ("Suelo", Hormigon), ("Pavimento", Hormigon), ("Patio", Hormigon), ("Bloqueo", Hormigon),
        ("Taller", Metal), ("Hierro", Metal), ("Metal", Metal), ("Acero", Metal), ("Alambre", Metal)
    };

    // ---------- Aplicar y quitar ----------

    [MenuItem(Menu + "Aplicar texturas", priority = 1)]
    public static void Aplicar()
    {
        Directory.CreateDirectory(Materiales);
        AssetDatabase.Refresh();
        var suelo = MaterialSuelo();
        int n = 0;

        // Las puertas dobles estan desligadas de su FBX: su material se pone en la escena
        var antes = new Dictionary<MeshRenderer, string[]>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.sharedMaterials.Any(m => m != null && Modelos.Contains(AssetDatabase.GetAssetPath(m))))
                antes[r] = r.sharedMaterials.Select(m => m != null ? m.name : null).ToArray();
        var porNombre = new Dictionary<string, Material>();

        foreach (string ruta in Modelos)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ruta);
            bool cambia = false;
            foreach (var original in AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Material>())
            {
                var m = original.name == "Material" ? suelo : Crear(original.name, original.GetColor("_BaseColor"), ruta.StartsWith(Puertas));
                if (m == null) continue;
                importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), original.name), m);
                porNombre[original.name] = m;
                cambia = true; n++;
            }
            if (cambia) importador.SaveAndReimport();
        }
        foreach (var par in antes)
        {
            var ms = par.Key.sharedMaterials;
            bool falta = false;
            for (int i = 0; i < ms.Length && i < par.Value.Length; i++)
                if (ms[i] == null && par.Value[i] != null && porNombre.TryGetValue(par.Value[i], out Material m)) { ms[i] = m; falta = true; }
            if (falta) Poner(par.Key, ms);
        }
        foreach (var (objeto, material) in SinMaterial)
        {
            var m = Crear(material, new Color(0.6f, 0.59f, 0.57f), false);
            foreach (var r in MallasSinMaterial(objeto))
                Poner(r, r.sharedMaterials.Select(_ => m).ToArray());
        }
        ArreglarPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("[Historia] " + n + " materiales enlazados. Guarda la escena.");
    }

    [MenuItem(Menu + "Rehacer materiales desde cero (pisa los cambios a mano)", priority = 21)]
    public static void Rehacer()
    {
        _rehacer = true;
        _hechos.Clear();
        try { Quitar(); Aplicar(); }
        finally { _rehacer = false; }
    }

    // Al rehacer se reescribe el mismo archivo, asi no se pierde ningun enlace
    private static bool _rehacer;
    private static readonly HashSet<string> _hechos = new HashSet<string>();

    private static Material YaHecho(string ruta)
    {
        return _rehacer && !_hechos.Contains(ruta) ? null : AssetDatabase.LoadAssetAtPath<Material>(ruta);
    }

    private static Material Guardar(Material m, string ruta)
    {
        _hechos.Add(ruta);
        var viejo = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (viejo == null) { AssetDatabase.CreateAsset(m, ruta); return m; }
        m.name = viejo.name;
        EditorUtility.CopySerialized(m, viejo);
        Object.DestroyImmediate(m);
        EditorUtility.SetDirty(viejo);
        return viejo;
    }

    [MenuItem(Menu + "Quitar texturas (colores lisos)", priority = 2)]
    public static void Quitar()
    {
        foreach (string ruta in Modelos)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ruta);
            foreach (var id in importador.GetExternalObjectMap().Keys.ToArray()) importador.RemoveRemap(id);
            importador.SaveAndReimport();
        }
        foreach (var (objeto, _) in SinMaterial)
            foreach (var r in MallasSinMaterial(objeto))
                PrefabUtility.RevertPropertyOverride(new SerializedObject(r).FindProperty("m_Materials"), InteractionMode.AutomatedAction);

        // Lo que se puso en la escena vuelve al material de su FBX
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var malla = r.GetComponent<MeshFilter>();
            var ms = r.sharedMaterials;
            if (malla == null || malla.sharedMesh == null || !ms.Any(m => m != null && AssetDatabase.GetAssetPath(m).StartsWith(Materiales))) continue;
            var delModelo = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(malla.sharedMesh)).OfType<Material>().ToArray();
            Poner(r, ms.Select(m => m == null ? null : delModelo.FirstOrDefault(d => Base(d.name) == m.name) ?? m).ToArray());
        }
        ArreglarPrefab();
        Debug.Log("[Historia] Texturas quitadas. Guarda la escena.");
    }

    // El prefab de la puerta doble exterior tambien va desligado de su FBX: cada hueco
    // toma el material que tenga ahora la misma malla en el modelo
    private static void ArreglarPrefab()
    {
        const string ruta = "Assets/_Posuying/Puertas/PuertaMaderaDobleExterior.prefab";
        var raiz = PrefabUtility.LoadPrefabContents(ruta);
        bool cambia = false;
        foreach (var r in raiz.GetComponentsInChildren<MeshRenderer>(true))
        {
            var malla = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
            var modelo = malla != null ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(malla)) : null;
            if (modelo == null) continue;
            var igual = modelo.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.sharedMesh == malla);
            if (igual == null) continue;
            var del = igual.GetComponent<MeshRenderer>().sharedMaterials;
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length && i < del.Length; i++)
                if (ms[i] != del[i] && (ms[i] == null || AssetDatabase.GetAssetPath(ms[i]).StartsWith(Materiales))) { ms[i] = del[i]; cambia = true; }
            r.sharedMaterials = ms;
        }
        if (cambia) PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
        PrefabUtility.UnloadPrefabContents(raiz);
    }

    private static void Poner(MeshRenderer r, Material[] materiales)
    {
        r.sharedMaterials = materiales;
        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
    }

    private static IEnumerable<MeshRenderer> MallasSinMaterial(string objeto)
    {
        foreach (string raiz in new[] { "Mapa_1erTercio", "Mapa_2doTercio" })
        {
            var g = GameObject.Find(raiz);
            if (g == null) { Debug.LogWarning("[Historia] Abre la escena Mapa"); yield break; }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == objeto) yield return r;
        }
    }

    // ---------- Materiales ----------

    // "46_Csl_Teja.021" y "46_Csl_Teja" son el mismo
    private static string Base(string nombre)
    {
        return System.Text.RegularExpressions.Regex.Replace(nombre.Replace(" (On)", "").Replace(" (Off)", ""), @"\.\d+$", "");
    }

    private static Material Crear(string original, Color color, bool puerta)
    {
        string nombre = Base(original);
        if (Lisos.Any(l => nombre.Contains(l))) return null;
        int k = System.Array.FindIndex(Tabla_, t => nombre.Contains(t.trozo));
        if (k < 0) { Debug.LogWarning("[Historia] Sin textura para " + original); return null; }
        var tipo = Tabla_[k].tipo;

        string ruta = Materiales + nombre + ".mat";
        var m = YaHecho(ruta);
        if (m != null) return m;

        m = new Material(Shader.Find("Posuying/Arcade Superficie"));
        m.SetTexture("_BaseMap", Tex(tipo.textura + "_Color"));
        m.SetTexture("_BumpMap", Tex(tipo.textura + "_Normal"));
        m.SetFloat("_Escala", tipo.escala);
        m.SetFloat("_Brillo", tipo.brillo);
        m.SetFloat("_Metal", tipo.metal);
        m.SetFloat("_Relieve", tipo.relieve);
        // Puertas y hojas de los portones se mueven: la textura va pegada a ellas
        m.SetFloat("_Local", puerta || nombre.Contains("Prt_") || nombre.Contains("Rotulo") ? 1f : 0f);

        // La tierra que rodea edificios es la misma que la del suelo: que no se note el corte
        if (nombre.Contains("Tierra") && !nombre.Contains("Nat_"))
        {
            m.SetFloat("_Escala", 0.3f);
            m.SetFloat("_Manchas", 0.3f);
            m.SetFloat("_Realce", 2.3f);
            m.SetColor("_BaseColor", Hex("#CDBCA6"));
            return Guardar(m, ruta);
        }

        // El tinte sale solo: que de media se vea del color que eligio quien hizo el modelo
        Color media = Media(tipo.textura);
        const float manchas = 0.35f;
        float suciedad = Mathf.Lerp(1f, 0.55f + 0.9f * (media.r * 0.33f + media.g * 0.34f + media.b * 0.33f), manchas);
        Color quiero = color.linear * (tipo.textura == "Hormigon" || tipo.textura == "Piedra" ? 0.65f : 0.85f);
        var tinte = new Color(quiero.r / (media.r * suciedad), quiero.g / (media.g * suciedad), quiero.b / (media.b * suciedad), 1f);
        float realce = Mathf.Clamp(tinte.maxColorComponent, 0.5f, 4f);
        tinte /= realce; tinte.a = 1f;
        m.SetFloat("_Manchas", manchas);
        m.SetFloat("_Realce", realce);
        m.SetColor("_BaseColor", tinte.gamma);
        return Guardar(m, ruta);
    }

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }

    private static Texture2D Tex(string n) { return AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + n + ".jpg"); }

    private static readonly Dictionary<string, Color> _medias = new Dictionary<string, Color>();

    private static Color Media(string textura)
    {
        if (_medias.TryGetValue(textura, out Color c)) return c;
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(Texturas + textura + "_Color.jpg"));
        var px = t.GetPixels32();
        Vector4 suma = Vector4.zero;
        int n = 0;
        for (int i = 0; i < px.Length; i += 37) { suma += (Vector4)((Color)px[i]).linear; n++; }
        Object.DestroyImmediate(t);
        return _medias[textura] = suma / n;
    }

    // ---------- Suelo ----------
    // El suelo es una sola malla para los tres tercios. Una imagen vista desde arriba
    // dice que hay en cada sitio: R asfalto, G tierra, B hierba, A barro humedo.
    // Se puede retocar a mano con cualquier editor de imagen.

    private const int Lado = 1024;

    private static Material MaterialSuelo()
    {
        const string ruta = Materiales + "Suelo_Historia.mat";
        var m = YaHecho(ruta);
        if (m != null) return m;
        if (_rehacer || !File.Exists(Mascara)) PintarSuelo();

        m = new Material(Shader.Find("Posuying/Arcade Terreno"));
        foreach (string t in new[] { "Asfalto", "Tierra", "Hierba", "Roca" })
        {
            m.SetTexture("_" + t, Tex(t + "_Color"));
            m.SetTexture("_" + t + "N", Tex(t + "_Normal"));
        }
        m.SetColor("_TinteTierra", Hex("#CDBCA6"));
        m.SetColor("_TinteHierba", Hex("#7F9C8C"));
        m.SetTexture("_Mascara", AssetDatabase.LoadAssetAtPath<Texture2D>(Mascara));
        var b = Suelo().bounds;
        m.SetVector("_MascaraZona", new Vector4(b.min.x, b.min.z, 1f / b.size.x, 1f / b.size.z));
        m.EnableKeyword("_CON_MASCARA");
        m.SetFloat("_ConMascara", 1f);
        return Guardar(m, ruta);
    }

    private static MeshRenderer Suelo() { return GameObject.Find("Mapa_3erTercio").transform.Find("3er Tercio/Plane").GetComponent<MeshRenderer>(); }

    private class Camino
    {
        public Vector2[] puntos; public float ancho; public bool asfalto;
        public Camino(bool a, float w, params float[] xz)
        {
            asfalto = a; ancho = w;
            puntos = new Vector2[xz.Length / 2];
            for (int i = 0; i < puntos.Length; i++) puntos[i] = new Vector2(xz[i * 2], xz[i * 2 + 1]);
        }
        public float Distancia(Vector2 p)
        {
            float mejor = float.MaxValue;
            for (int i = 1; i < puntos.Length; i++)
            {
                Vector2 a = puntos[i - 1], ab = puntos[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                mejor = Mathf.Min(mejor, (a + ab * t - p).magnitude);
            }
            return mejor - ancho * 0.5f;
        }
    }

    // Siguen por donde se anda de verdad (rutas del NavMesh entre puertas y edificios)
    private static readonly Camino[] Caminos =
    {
        // Tercio 1: calle principal de puesto a porton, y ramales
        new Camino(true, 9f, 6, 48, -19, 50, -60, 50.5f, -118, 50, -138, 52, -148, 64),
        new Camino(true, 7f, -74, 50, -74, 60), new Camino(true, 8f, -101, 50, -101, 38), new Camino(true, 7f, -61, 50, -61, 42),
        // Calles de la ciudad de fondo, lo que asoma por encima del muro
        new Camino(true, 9f, -36, 40, -36, -80, -200, -80), new Camino(true, 9f, -138, 40, -138, -80),
        // Bajada al tercio 2 y su calle
        new Camino(false, 6f, -145, 60, -150, 80, -152, 95, -161, 112, -161, 165, -167, 172, -190, 174, -197, 184),
        new Camino(false, 4f, -161, 128, -170, 128), new Camino(false, 4f, -161, 105, -168, 104),
        // Salida del laberinto, control y bajada en zigzag a la base
        new Camino(false, 5f, -139, 258, -130, 256, -128, 200, -127, 148, -120, 133, -114, 131),
        new Camino(false, 6f, -64, 131, -30, 134, -12, 146), new Camino(false, 6f, -12, 146, -30, 150, -78, 150, -82, 157, -60, 162, -37, 167, -42, 190, -45, 215),
        // Tercio 3: de la rampa a cada edificio
        new Camino(false, 6f, -45, 215, -66, 224, -79, 238, -77, 262), new Camino(false, 4f, -78, 258, -92, 262, -101, 264, -101, 284),
        new Camino(false, 6f, -45, 215, -39, 236, -36, 250), new Camino(false, 5f, -36, 250, -21, 253, -6, 252, 1, 250), new Camino(false, 3.5f, -30, 251, -30, 246),
        new Camino(false, 4f, -23, 253, -23, 284), new Camino(false, 4f, -7, 252, -7, 284),
        new Camino(false, 4.5f, -42, 195, -26, 188, -16, 187, -8, 176), new Camino(false, 3.5f, -48, 216, -57, 220), new Camino(false, 4f, -77, 262, -62, 276, -40, 270, -36, 250)
    };

    private static float Ruido(float x, float z, float metros, float d) { return Mathf.PerlinNoise(x / metros + d + 100f, z / metros + d * 1.7f + 100f); }

    [MenuItem(Menu + "Volver a pintar las zonas del suelo", priority = 20)]
    public static void PintarSuelo()
    {
        var suelo = Suelo();
        var b = suelo.bounds;
        var choque = suelo.GetComponent<Collider>();
        const int M = Lado / 2;                       // obstaculos a media resolucion
        float px = b.size.x / M, pz = b.size.z / M;
        var lejos = new float[M * M];                 // metros hasta la pared mas cercana
        Physics.SyncTransforms();
        for (int j = 0; j < M; j++)
            for (int i = 0; i < M; i++)
            {
                var o = new Vector3(b.min.x + (i + 0.5f) * px, b.max.y + 100f, b.min.z + (j + 0.5f) * pz);
                bool hay = false;
                if (choque.Raycast(new Ray(o, Vector3.down), out RaycastHit s, 400f))
                    hay = Physics.Raycast(new Vector3(o.x, s.point.y + 1.6f, o.z), Vector3.down, out RaycastHit h, 1.3f, ~0, QueryTriggerInteraction.Ignore) && h.collider != choque
                          || Physics.CheckSphere(new Vector3(o.x, s.point.y + 1f, o.z), 0.3f, ~0, QueryTriggerInteraction.Ignore);
                lejos[j * M + i] = hay ? 0f : 1e6f;
            }
        float dg = Mathf.Sqrt(px * px + pz * pz);
        for (int pasada = 0; pasada < 2; pasada++)
            for (int n = 0; n < M * M; n++)
            {
                int q = pasada == 0 ? n : M * M - 1 - n, i = q % M, j = q / M, s = pasada == 0 ? -1 : 1;
                float v = lejos[q];
                if (i + s >= 0 && i + s < M) v = Mathf.Min(v, lejos[q + s] + px);
                if (j + s >= 0 && j + s < M)
                {
                    v = Mathf.Min(v, lejos[q + s * M] + pz);
                    if (i > 0) v = Mathf.Min(v, lejos[q + s * M - 1] + dg);
                    if (i < M - 1) v = Mathf.Min(v, lejos[q + s * M + 1] + dg);
                }
                lejos[q] = v;
            }

        var pixeles = new Color[Lado * Lado];
        for (int j = 0; j < Lado; j++)
            for (int i = 0; i < Lado; i++)
            {
                float x = b.min.x + (i + 0.5f) * b.size.x / Lado, z = b.min.z + (j + 0.5f) * b.size.z / Lado;
                float altura = choque.Raycast(new Ray(new Vector3(x, b.max.y + 100f, z), Vector3.down), out RaycastHit s, 400f) ? s.point.y : 0f;
                float grande = Ruido(x, z, 14f, 3f), fino = Ruido(x, z, 3.2f, 9f), r = grande * 0.65f + fino * 0.35f;
                var p = new Vector2(x + (fino - 0.5f) * 1.6f, z + (Ruido(x, z, 3.5f, 21f) - 0.5f) * 1.6f);

                float asfalto = 0f, camino = 0f, dCamino = 1e6f;
                foreach (var c in Caminos)
                {
                    float d = c.Distancia(p);
                    dCamino = Mathf.Min(dCamino, d);
                    float peso = Mathf.InverseLerp(0.9f, -0.5f, d);
                    if (c.asfalto) asfalto = Mathf.Max(asfalto, peso); else camino = Mathf.Max(camino, peso);
                }

                // Cuanta hierba, segun el tercio (se saben por la altura del suelo)
                float pared = Mathf.InverseLerp(2.2f, 0.3f, lejos[(j / 2) * M + i / 2]);
                float hierba, barro = 0f;
                if (altura > -8f) hierba = Mathf.InverseLerp(0.44f, 0.62f, r + Mathf.Clamp01(dCamino / 14f) * 0.16f);      // ciudad
                else if (altura > -30f) hierba = Mathf.InverseLerp(0.54f, 0.7f, r + Mathf.Clamp01(dCamino / 20f) * 0.12f); // aldea: tierra pisada
                else                                                                                                       // base: barro
                {
                    hierba = Mathf.InverseLerp(0.46f, 0.62f, r + Mathf.Clamp01((dCamino - 3f) / 14f) * 0.2f);
                    barro = Mathf.Clamp01(Mathf.InverseLerp(4f, 0f, dCamino) * 0.8f + Mathf.InverseLerp(0.55f, 0.35f, r) * 0.6f);
                }
                hierba = Mathf.Max(hierba, pared * Mathf.InverseLerp(0.3f, 0.55f, fino));      // la que crece al pie de los muros
                float firme = Mathf.Max(asfalto, camino);
                hierba *= 1f - firme;
                float tierra = (1f - asfalto) * (1f - hierba);
                pixeles[j * Lado + i] = new Color(asfalto, tierra, hierba, barro);
            }

        var t = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false, true);
        t.SetPixels(pixeles);
        File.WriteAllBytes(Mascara, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(Mascara);
        var ti = (TextureImporter)AssetImporter.GetAtPath(Mascara);
        ti.sRGBTexture = false;
        ti.alphaIsTransparency = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = Lado;
        ti.SaveAndReimport();
    }
}
