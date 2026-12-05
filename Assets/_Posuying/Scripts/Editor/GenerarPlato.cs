using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Posuying > Sala > Generar plato
//
// Crea el prefab del plato de la sala de espera (Resources/Plato/PlatoSala) con
// sus texturas, materiales y postprocesado (en Materiales/Plato). El prefab se
// puede retocar despues a mano; si se vuelve a generar, esos retoques se pierden.
//
// Disposicion (en metros, respecto al centro de la fila): los jugadores en fila
// en el origen, mirando hacia +Z, que es donde se pone la camara de la sala.
public static class GenerarPlato
{
    private const string CarpetaRecursos = "Assets/_Posuying/Resources/Plato";
    private const string CarpetaMateriales = "Assets/_Posuying/Materiales/Plato";
    private const string RutaPrefab = CarpetaRecursos + "/PlatoSala.prefab";
    private const string Props = "Assets/_Posuying/Arte/Props/";

    [MenuItem("Posuying/Sala/Generar plató")]
    public static void Generar()
    {
        Carpeta(CarpetaRecursos);
        Carpeta(CarpetaMateriales);

        var unlit = Shader.Find("Posuying/Plato Unlit");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (unlit == null || lit == null) { Debug.LogError("[Plato] Falta un sombreador (Posuying/Plato Unlit o URP Lit)"); return; }

        // ---- Texturas (hechas aqui: nada que bajar ni licenciar) ----
        var texSuelo = GuardarTextura(TexturaSuelo(1024), CarpetaMateriales + "/SueloPlato.png", true, true);
        var texAnillo = GuardarTextura(TexturaAnillo(256), CarpetaMateriales + "/AnilloPlato.png", false, false);
        var texSombra = GuardarTextura(TexturaSombra(128), CarpetaMateriales + "/SombraPlato.png", false, false);
        var texPolvo = GuardarTextura(TexturaPolvo(64), CarpetaMateriales + "/PolvoPlato.png", false, false);

        // ---- Materiales ----
        var matSuelo = Mat("MatSueloPlato", lit, m =>
        {
            m.SetTexture("_BaseMap", texSuelo);
            m.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            m.SetColor("_BaseColor", new Color(0.62f, 0.63f, 0.66f));
            m.SetFloat("_Smoothness", 0.32f);
            m.SetFloat("_Metallic", 0f);
        });
        var matAnillo = Mat("MatAnilloPlato", unlit, m =>
        {
            m.SetTexture("_BaseMap", texAnillo);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_NieblaHacia", 0f);
            m.renderQueue = 3000;
        });
        var matSombra = Mat("MatSombraPlato", unlit, m =>
        {
            m.SetTexture("_BaseMap", texSombra);
            m.SetFloat("_SrcBlend", (float)BlendMode.DstColor);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_NieblaHacia", 1f);
            m.renderQueue = 2990;
        });
        var matPolvo = Mat("MatPolvoPlato", unlit, m =>
        {
            m.SetTexture("_BaseMap", texPolvo);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_NieblaHacia", 0f);
            m.renderQueue = 3000;
        });
        var perfil = Perfil(CarpetaMateriales + "/PerfilPlato.asset");

        // ---- El prefab ----
        var raiz = new GameObject("PlatoSala");
        var plato = raiz.AddComponent<PlatoSala>();

        var centro = new GameObject("CentroFila").transform;
        centro.SetParent(raiz.transform, false);
        plato.centroFila = centro;

        // Suelo: se ve un cuadrado enorme que se pierde en la bruma
        var suelo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        suelo.name = "Suelo";
        Object.DestroyImmediate(suelo.GetComponent<Collider>());
        suelo.transform.SetParent(raiz.transform, false);
        suelo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        suelo.transform.localScale = new Vector3(80f, 80f, 1f);
        var rSuelo = suelo.GetComponent<MeshRenderer>();
        rSuelo.sharedMaterial = matSuelo;
        rSuelo.shadowCastingMode = ShadowCastingMode.Off;

        var fisico = new GameObject("SueloFisico");
        fisico.transform.SetParent(raiz.transform, false);
        var caja = fisico.AddComponent<BoxCollider>();
        caja.size = new Vector3(80f, 1f, 80f);
        caja.center = new Vector3(0f, -0.5f, 0f);

        // Techo que solo hace sombra: tapa la luz de la luna, que aqui no pinta nada
        var techo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        techo.name = "TechoSoloSombra";
        Object.DestroyImmediate(techo.GetComponent<Collider>());
        techo.transform.SetParent(raiz.transform, false);
        techo.transform.localPosition = new Vector3(0f, 16f, 0f);
        techo.transform.localScale = new Vector3(140f, 1f, 140f);
        var rTecho = techo.GetComponent<MeshRenderer>();
        rTecho.sharedMaterial = matSuelo;
        rTecho.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        rTecho.receiveShadows = false;

        // ---- Luces: foco calido de frente, dos contraluces frios y un farol ----
        var luces = new GameObject("Luces").transform;
        luces.SetParent(raiz.transform, false);
        var clave = Foco(luces, "FocoClave", new Vector3(1.8f, 3.7f, 3.9f), new Vector3(0f, 1f, 0f),
                         new Color(1f, 0.9f, 0.78f), 55f, 14f, 64f, true);
        var contraIzq = Foco(luces, "ContraluzIzquierda", new Vector3(-3.7f, 3.5f, -3.4f), new Vector3(-0.4f, 1.35f, 0f),
                             new Color(0.55f, 0.7f, 1f), 45f, 11f, 46f, false);
        var contraDer = Foco(luces, "ContraluzDerecha", new Vector3(3.7f, 3.5f, -3.4f), new Vector3(0.4f, 1.35f, 0f),
                             new Color(0.55f, 0.7f, 1f), 45f, 11f, 46f, false);
        // Los contraluces apuntan hacia la camara: en la bruma, poco haz (si no, la parte de arriba se llena de resplandor)
        contraIzq.gameObject.AddComponent<AjusteLuzBruma>().dispersion = 0.25f;
        contraDer.gameObject.AddComponent<AjusteLuzBruma>().dispersion = 0.25f;

        // ---- Atrezo en la penumbra: un campamento antes de entrar ----
        var atrezo = new GameObject("Atrezo").transform;
        atrezo.SetParent(raiz.transform, false);
        Prop(atrezo, "Sacos_Terreros", new Vector3(-4.3f, 0f, -6.3f), 16f);
        Prop(atrezo, "Sacos_Terreros", new Vector3(-2.8f, 0f, -6.75f), 7f);
        Prop(atrezo, "Sacos_Terreros", new Vector3(-3.55f, 0.46f, -6.5f), 12f);
        Prop(atrezo, "Sacos_Terreros", new Vector3(3.2f, 0f, -7.1f), -10f);
        Prop(atrezo, "Sacos_Terreros", new Vector3(4.7f, 0f, -6.6f), -24f);
        Prop(atrezo, "Bidon", new Vector3(5.7f, 0f, -5.3f), 10f);
        Prop(atrezo, "Bidon", new Vector3(6.35f, 0f, -6.05f), 55f);
        Prop(atrezo, "Rueda_Camion", new Vector3(5.1f, 0f, -4.6f), 62f, new Vector3(0f, 0f, 9f));
        Prop(atrezo, "Caja_Suministros", new Vector3(-5.9f, 0f, -4.7f), 12f);
        Prop(atrezo, "Caja_Suministros", new Vector3(-5.25f, 0f, -5.05f), -8f);
        Prop(atrezo, "Caja_Suministros", new Vector3(-5.55f, 0.38f, -4.9f), 27f);
        var farol = Prop(atrezo, "Farol", new Vector3(-5.5f, 0.76f, -4.85f), 0f);
        Prop(atrezo, "Maleta", new Vector3(-4.4f, 0f, -4.1f), 38f);
        Prop(atrezo, "Botiquin", new Vector3(-2.75f, 0.5f, -6.7f), 15f);
        Prop(atrezo, "Carretilla", new Vector3(7.6f, 0f, -3.4f), -72f);
        Prop(atrezo, "Poste", new Vector3(-8.5f, 0f, -11.5f), 0f);
        Prop(atrezo, "Letrero", new Vector3(7f, 0f, -10.5f), -22f);

        Vector3 llama = farol != null ? farol.transform.localPosition + new Vector3(0f, 0.2f, 0f) : new Vector3(-5.5f, 1f, -4.85f);
        var luzFarol = Puntual(luces, "LuzFarol", llama, new Color(1f, 0.6f, 0.3f), 3f, 4.5f);

        plato.luces = new[] { clave, contraIzq, contraDer, luzFarol };

        // ---- Polvo flotando en la luz ----
        var polvoGo = new GameObject("Polvo");
        polvoGo.transform.SetParent(raiz.transform, false);
        polvoGo.transform.localPosition = new Vector3(0f, 1.7f, 0.6f);
        plato.polvo = Polvo(polvoGo, matPolvo);

        // ---- Postprocesado propio (global, pero solo encendido mientras se ve la sala) ----
        var volGo = new GameObject("Postprocesado");
        volGo.transform.SetParent(raiz.transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 20f;
        vol.sharedProfile = perfil;
        plato.volumen = vol;

        plato.materialAnillo = matAnillo;
        plato.materialSombra = matSombra;

        PrefabUtility.SaveAsPrefabAsset(raiz, RutaPrefab);
        Object.DestroyImmediate(raiz);
        AssetDatabase.SaveAssets();
        Debug.Log("[Plato] Plato de la sala generado en " + RutaPrefab);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefab);
    }

    // ---------- Piezas ----------

    private static Light Foco(Transform padre, string nombre, Vector3 pos, Vector3 mira, Color color,
                              float intensidad, float alcance, float angulo, bool sombras)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.rotation = Quaternion.LookRotation(mira - pos, Vector3.up);
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = color;
        l.intensity = intensidad;
        l.range = alcance;
        l.spotAngle = angulo;
        l.innerSpotAngle = angulo * 0.5f;
        l.shadows = sombras ? LightShadows.Soft : LightShadows.None;
        l.shadowStrength = 0.85f;
        return l;
    }

    private static Light Puntual(Transform padre, string nombre, Vector3 pos, Color color, float intensidad, float alcance)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensidad;
        l.range = alcance;
        l.shadows = LightShadows.None;
        return l;
    }

    // 'pos.y' es la altura de la BASE del objeto (cada modelo trae su pivote donde quiere)
    private static GameObject Prop(Transform padre, string nombre, Vector3 pos, float giroY, Vector3? giroExtra = null)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Props + nombre + ".fbx");
        if (fbx == null) { Debug.LogWarning("[Plato] No encuentro el atrezo " + nombre); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        go.transform.SetParent(padre, false);
        go.transform.localRotation = Quaternion.Euler(giroExtra ?? Vector3.zero) * Quaternion.Euler(0f, giroY, 0f);
        go.transform.localPosition = pos;

        bool hay = false;
        Bounds b = default;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!hay) { b = r.bounds; hay = true; } else b.Encapsulate(r.bounds);
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        if (hay) go.transform.position += Vector3.up * (pos.y - b.min.y);
        return go;
    }

    private static ParticleSystem Polvo(GameObject go, Material material)
    {
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.02f);
        main.startColor = new Color(1f, 0.96f, 0.9f, 0.55f);
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        var emision = ps.emission;
        emision.rateOverTime = 22f;

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(7.5f, 3.2f, 5f);

        var ruido = ps.noise;
        ruido.enabled = true;
        ruido.strength = 0.06f;
        ruido.frequency = 0.25f;
        ruido.scrollSpeed = 0.05f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        var render = go.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = material;
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        return ps;
    }

    // ---------- Postprocesado ----------

    private static VolumeProfile Perfil(string ruta)
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ruta) != null) AssetDatabase.DeleteAsset(ruta);
        var perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(perfil, ruta);

        var bloom = Componente<Bloom>(perfil);
        bloom.intensity.value = 0.9f;
        bloom.threshold.value = 0.95f;
        bloom.scatter.value = 0.7f;
        bloom.tint.value = Color.white;

        var vineta = Componente<Vignette>(perfil);
        vineta.color.value = Color.black;
        vineta.center.value = new Vector2(0.5f, 0.5f);
        vineta.intensity.value = 0.42f;
        vineta.smoothness.value = 0.55f;
        vineta.rounded.value = false;

        // El fondo (atrezo) algo desenfocado; los jugadores, nitidos
        var desenfoque = Componente<DepthOfField>(perfil);
        desenfoque.mode.value = DepthOfFieldMode.Gaussian;
        desenfoque.gaussianStart.value = 8.5f;
        desenfoque.gaussianEnd.value = 20f;
        desenfoque.gaussianMaxRadius.value = 1f;
        desenfoque.highQualitySampling.value = false;

        var color = Componente<ColorAdjustments>(perfil);
        color.postExposure.value = 0.1f;
        color.contrast.value = 12f;
        color.saturation.value = -6f;
        color.colorFilter.value = new Color(1f, 0.985f, 0.96f);
        color.hueShift.value = 0f;

        EditorUtility.SetDirty(perfil);
        return perfil;
    }

    private static T Componente<T>(VolumeProfile perfil) where T : VolumeComponent
    {
        var c = perfil.Add<T>(true);
        c.name = typeof(T).Name;
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, perfil);
        return c;
    }

    // ---------- Texturas ----------

    // Hormigon oscuro y gastado, que se repite sin costuras
    private static Texture2D TexturaSuelo(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                float manchas = Fbm(u, v, 3, 4, 11.3f);
                float grano = Fbm(u, v, 48, 2, 37.1f);
                float lamparones = Fbm(u, v, 7, 3, 91.7f);
                float valor = 0.30f + (manchas - 0.5f) * 0.12f + (grano - 0.5f) * 0.07f;
                valor -= Mathf.Clamp01((lamparones - 0.6f) * 4f) * 0.07f;
                byte g = (byte)(Mathf.Clamp01(valor) * 255f);
                px[y * n + x] = new Color32(g, (byte)(g * 0.99f), (byte)(g * 0.965f), 255);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Suma de varias escalas de ruido, cada una repetida 'ciclos' veces por lado
    private static float Fbm(float u, float v, int ciclos, int octavas, float semilla)
    {
        float suma = 0f, peso = 0f, amp = 1f;
        int f = ciclos;
        for (int o = 0; o < octavas; o++)
        {
            suma += Repetible(u * f, v * f, f, semilla + o * 17.17f) * amp;
            peso += amp;
            amp *= 0.5f;
            f *= 2;
        }
        return suma / peso;
    }

    // Perlin que encaja consigo mismo cada 'p' unidades (mezcla de cuatro copias desplazadas)
    private static float Repetible(float x, float y, float p, float s)
    {
        float a = Mathf.PerlinNoise(s + x, s + y);
        float b = Mathf.PerlinNoise(s + x - p, s + y);
        float c = Mathf.PerlinNoise(s + x, s + y - p);
        float d = Mathf.PerlinNoise(s + x - p, s + y - p);
        float tx = x / p, ty = y / p;
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    // Anillo fino con un halo suave y un velo muy tenue dentro
    private static Texture2D TexturaAnillo(int n)
    {
        return Radial(n, r =>
        {
            float linea = Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.03f, 2f));
            float halo = Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.13f, 2f)) * 0.32f;
            float velo = Mathf.Clamp01(1f - r / 0.8f) * 0.08f;
            float a = r > 0.98f ? 0f : Mathf.Clamp01(linea + halo + velo);
            return new Color(a, a, a, a);
        });
    }

    // Sombra de contacto: oscurece el centro (se multiplica por lo que hay debajo)
    private static Texture2D TexturaSombra(int n)
    {
        return Radial(n, r =>
        {
            float s = Mathf.Clamp01(1f - r);
            float v = 1f - Mathf.Pow(s * s * (3f - 2f * s), 1.4f) * 0.62f;
            return new Color(v, v, v, 1f);
        });
    }

    // Mota de polvo: un punto blando
    private static Texture2D TexturaPolvo(int n)
    {
        return Radial(n, r =>
        {
            float a = r >= 1f ? 0f : Mathf.Exp(-r * r * 6f);
            return new Color(1f, 1f, 1f, a);
        });
    }

    private static Texture2D Radial(int n, System.Func<float, Color> f)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                px[y * n + x] = f(Mathf.Sqrt(dx * dx + dy * dy));
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D GuardarTextura(Texture2D tex, string ruta, bool color, bool repetir)
    {
        File.WriteAllBytes(ruta, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.textureType = TextureImporterType.Default;
        imp.sRGBTexture = color;
        imp.wrapMode = repetir ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        // Solo el suelo con mipmaps: el anillo, visto tan en rasante, cogia uno borroso
        // y su brillo se repartia por todo el cuadrado (se veia una alfombra oscura)
        imp.mipmapEnabled = repetir;
        imp.anisoLevel = repetir ? 8 : 1;
        imp.alphaSource = TextureImporterAlphaSource.FromInput;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    private static Material Mat(string nombre, Shader shader, System.Action<Material> ajustar)
    {
        string ruta = CarpetaMateriales + "/" + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, ruta); }
        else m.shader = shader;
        ajustar(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void Carpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        Carpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
