using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Posuying > Gore > Montar recursos
//
// Deja listo todo lo que usa el desmembramiento. Se puede repetir sin miedo:
// rehace los recursos con los mismos nombres.
//   - Materiales de carne, hueso, tuetano y sangre.
//   - La textura de la gota (hecha aqui, nada que bajar ni licenciar).
//   - Prefabs en Resources/Gore: los dos munones (del FBX de Blender) y las dos
//     sangres (salpicadura del corte y chorro del munon).
//   - Heridas de bala: dos texturas con relieve (agujero, y abierta con hueso)
//     y el grumo de carne que salta con la escopeta. Todo hecho aqui.
//   - Resources/Gore/AjustesGore con todo enlazado.
//   - Read/Write en las mallas de los enemigos: sin eso no se pueden cortar.
public static class MontarGore
{
    private const string CarpetaArte = "Assets/_Posuying/Arte/Gore";
    private const string CarpetaMat = CarpetaArte + "/Materiales";
    private const string CarpetaRes = "Assets/_Posuying/Resources/Gore";
    private const string Fbx = CarpetaArte + "/Munones.fbx";

    [MenuItem("Posuying/Gore/Montar recursos")]
    public static void Montar()
    {
        Carpeta(CarpetaMat);
        Carpeta(CarpetaRes);

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var particulas = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (lit == null || particulas == null) { Debug.LogError("[Gore] Faltan los sombreadores de URP"); return; }

        // ---- Materiales ----
        var fibras = GuardarTextura(TexturaCarne(256), CarpetaMat + "/Gore_Carne.png", TextureWrapMode.Repeat);
        var carne = Mat("Gore_Carne", lit, m =>
        {
            m.SetTexture("_BaseMap", fibras);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_Smoothness", 0.78f);     // humeda
            m.SetFloat("_Metallic", 0f);
        });
        var hueso = Mat("Gore_Hueso", lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.80f, 0.74f, 0.62f));
            m.SetFloat("_Smoothness", 0.3f);
            m.SetFloat("_Metallic", 0f);
        });
        var tuetano = Mat("Gore_Tuetano", lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.22f, 0.05f, 0.03f));
            m.SetFloat("_Smoothness", 0.6f);
            m.SetFloat("_Metallic", 0f);
        });
        var gota = GuardarTextura(TexturaGota(64), CarpetaMat + "/Gore_Gota.png", TextureWrapMode.Clamp);
        var sangre = Mat("Gore_Sangre", particulas, m =>
        {
            m.SetTexture("_BaseMap", gota);
            m.SetColor("_BaseColor", Color.white);
            // Transparente con mezcla alfa normal
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        });

        // ---- FBX de los munones: sus materiales pasan a ser los nuestros ----
        var imp = AssetImporter.GetAtPath(Fbx) as ModelImporter;
        if (imp == null) { Debug.LogError("[Gore] No encuentro " + Fbx + ". Generalo con FuentesArte/Gore/crear_munones.py"); return; }
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        imp.bakeAxisConversion = true;
        imp.importAnimation = false;
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Gore_Carne"), carne);
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Gore_Hueso"), hueso);
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Gore_Tuetano"), tuetano);
        imp.SaveAndReimport();

        var munonLimpio = PrefabMunon("Munon_Limpio");
        var munonDesgarrado = PrefabMunon("Munon_Desgarrado");

        // ---- Sangre ----
        var sangreCorte = PrefabSangreCorte(sangre);
        var sangreMunon = PrefabSangreMunon(sangre);

        var machete = PrefabMachete(lit);

        // ---- Escopeta: heridas y grumos ----
        var herida = MatHerida("Gore_Herida", lit, false);
        var heridaGrande = MatHerida("Gore_HeridaGrande", lit, true);
        var grumo = PrefabGrumo(carne);

        // ---- Ajustes ----
        string rutaAjustes = CarpetaRes + "/AjustesGore.asset";
        var ajustes = AssetDatabase.LoadAssetAtPath<AjustesGore>(rutaAjustes);
        if (ajustes == null)
        {
            ajustes = ScriptableObject.CreateInstance<AjustesGore>();
            AssetDatabase.CreateAsset(ajustes, rutaAjustes);
        }
        ajustes.carne = carne;
        ajustes.munonLimpio = munonLimpio;
        ajustes.munonDesgarrado = munonDesgarrado;
        ajustes.sangreCorte = sangreCorte;
        ajustes.sangreMunon = sangreMunon;
        ajustes.machete = machete;
        ajustes.herida = herida;
        ajustes.heridaGrande = heridaGrande;
        ajustes.grumo = grumo;
        EditorUtility.SetDirty(ajustes);

        // ---- Mallas de los enemigos legibles ----
        int cambiados = MallasLegibles();

        AssetDatabase.SaveAssets();
        Debug.Log("[Gore] Recursos montados. Modelos de enemigo pasados a Read/Write: " + cambiados);
    }

    // ------------------------------------------------------------------

    private static GameObject PrefabMunon(string nombre)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var origen = modelo != null ? modelo.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == nombre) : null;
        if (origen == null) { Debug.LogError("[Gore] El FBX no trae " + nombre); return null; }

        var go = new GameObject(nombre);
        go.AddComponent<MeshFilter>().sharedMesh = origen.sharedMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = origen.GetComponent<MeshRenderer>().sharedMaterials;
        mr.shadowCastingMode = ShadowCastingMode.Off;   // es pequeno: no merece sombra
        return Guardar(go, CarpetaRes + "/" + nombre + ".prefab");
    }

    private static GameObject PrefabMachete(Shader lit)
    {
        const string fbx = CarpetaArte + "/Machete.fbx";
        var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (imp == null) { Debug.LogWarning("[Gore] No encuentro " + fbx + ". Generalo con FuentesArte/Gore/crear_machete.py"); return null; }
        System.Func<string, Color, float, float, Material> metal = (nombre, color, brillo, metalico) => Mat(nombre, lit, m =>
        {
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", brillo);
            m.SetFloat("_Metallic", metalico);
        });
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        imp.bakeAxisConversion = true;
        imp.importAnimation = false;
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Machete_Hoja"), metal("Machete_Hoja", new Color(0.20f, 0.20f, 0.21f), 0.45f, 0.6f));
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Machete_Filo"), metal("Machete_Filo", new Color(0.62f, 0.62f, 0.64f), 0.7f, 0.7f));
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Machete_Mango"), metal("Machete_Mango", new Color(0.05f, 0.035f, 0.025f), 0.25f, 0f));
        imp.SaveAndReimport();

        var origen = AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentInChildren<MeshFilter>(true);
        var go = new GameObject("Machete");
        go.AddComponent<MeshFilter>().sharedMesh = origen.sharedMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = origen.GetComponent<MeshRenderer>().sharedMaterials;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        return Guardar(go, CarpetaRes + "/Machete.prefab");
    }

    // Salpicadura del corte: gotas estiradas que salen en la direccion del golpe
    // y una nube corta de niebla roja. Mira a +Z.
    private static GameObject PrefabSangreCorte(Material mat)
    {
        var go = new GameObject("SangreCorte");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.026f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0f, 0f), new Color(0.28f, 0.01f, 0.01f));
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 120;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 28f;
        forma.radius = 0.03f;

        Encoger(ps);
        Chocar(ps);
        Estirar(go, mat, 0.035f);

        var niebla = new GameObject("Niebla");
        niebla.transform.SetParent(go.transform, false);
        var pn = niebla.AddComponent<ParticleSystem>();
        var mn = pn.main;
        mn.duration = 0.2f;
        mn.loop = false;
        mn.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        mn.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        mn.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        mn.startColor = new Color(0.18f, 0.005f, 0.005f, 0.45f);
        mn.simulationSpace = ParticleSystemSimulationSpace.World;
        mn.scalingMode = ParticleSystemScalingMode.Shape;
        mn.maxParticles = 12;
        var emn = pn.emission;
        emn.rateOverTime = 0f;
        emn.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var fn = pn.shape;
        fn.shapeType = ParticleSystemShapeType.Cone;
        fn.angle = 35f;
        fn.radius = 0.02f;
        var tam = pn.sizeOverLifetime;
        tam.enabled = true;
        tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
        var col = pn.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rn = niebla.GetComponent<ParticleSystemRenderer>();
        rn.sharedMaterial = mat;
        rn.renderMode = ParticleSystemRenderMode.Billboard;

        return Guardar(go, CarpetaRes + "/SangreCorte.prefab");
    }

    // Chorro del munon: sale a latidos durante algo mas de un segundo y medio.
    // Mira a +Z (a lo largo del miembro, hacia fuera).
    private static GameObject PrefabSangreMunon(Material mat)
    {
        var go = new GameObject("SangreMunon");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 1.8f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.018f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0f, 0f), new Color(0.26f, 0.01f, 0.01f));
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 200;
        main.stopAction = ParticleSystemStopAction.Destroy;

        // Latidos: sube y baja, cada vez mas flojo
        var latidos = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.12f, 0.25f), new Keyframe(0.25f, 0.85f),
            new Keyframe(0.38f, 0.2f), new Keyframe(0.52f, 0.6f), new Keyframe(0.66f, 0.12f),
            new Keyframe(0.8f, 0.35f), new Keyframe(1f, 0f));
        var em = ps.emission;
        em.rateOverTime = new ParticleSystem.MinMaxCurve(90f, latidos);

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 12f;
        forma.radius = 0.02f;

        Encoger(ps);
        Chocar(ps);
        Estirar(go, mat, 0.03f);
        return Guardar(go, CarpetaRes + "/SangreMunon.prefab");
    }

    private static void Encoger(ParticleSystem ps)
    {
        var tam = ps.sizeOverLifetime;
        tam.enabled = true;
        tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.5f));
    }

    // Las gotas mueren al tocar el suelo o una pared (no atraviesan nada)
    private static void Chocar(ParticleSystem ps)
    {
        var c = ps.collision;
        c.enabled = true;
        c.type = ParticleSystemCollisionType.World;
        c.mode = ParticleSystemCollisionMode.Collision3D;
        c.quality = ParticleSystemCollisionQuality.Medium;
        c.dampen = 0.8f;
        c.bounce = 0f;
        c.lifetimeLoss = 1f;
        c.collidesWith = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Ragdoll", "Player");
    }

    private static void Estirar(GameObject go, Material mat, float porVelocidad)
    {
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = porVelocidad;
        r.lengthScale = 2.2f;
    }

    // ---- Heridas de bala ----
    // Capas de fuera a dentro: salpicadura de sangre, borde de piel levantado,
    // grasa, musculo y agujero. En la grande, en vez de agujero asoma el hueso roto.

    private static Material MatHerida(string nombre, Shader lit, bool grande)
    {
        const int lado = 256;
        var color = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
        var alturas = new float[lado, lado];
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                color.SetPixel(x, y, PuntoHerida((x + 0.5f) / lado * 2f - 1f, (y + 0.5f) / lado * 2f - 1f, grande, out float h));
                alturas[x, y] = h;
            }
        color.Apply();
        var relieve = new Texture2D(lado, lado, TextureFormat.RGBA32, false, true);
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                float A(int i, int j) => alturas[Mathf.Clamp(i, 0, lado - 1), Mathf.Clamp(j, 0, lado - 1)];
                var n = new Vector3((A(x - 1, y) - A(x + 1, y)) * 9f, (A(x, y - 1) - A(x, y + 1)) * 9f, 1f).normalized;
                relieve.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        relieve.Apply();
        var tColor = GuardarTextura(color, CarpetaMat + "/" + nombre + ".png", TextureWrapMode.Clamp);
        string rutaN = CarpetaMat + "/" + nombre + "_N.png";
        var tRelieve = GuardarTextura(relieve, rutaN, TextureWrapMode.Clamp);
        var imp = (TextureImporter)AssetImporter.GetAtPath(rutaN);
        if (imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
        tRelieve = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaN);

        return Mat(nombre, lit, m =>
        {
            m.SetTexture("_BaseMap", tColor);
            m.SetTexture("_BumpMap", tRelieve);
            m.EnableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.72f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent - 50;
        });
    }

    // x, y de -1 a 1
    private static Color PuntoHerida(float x, float y, bool grande, out float altura)
    {
        float s = grande ? 31f : 0f;
        float N(float f, float d) => Mathf.PerlinNoise(x * f + d + s + 60f, y * f + d + s + 60f) - 0.5f;
        float borde = N(2.6f, 0f) * 0.34f + N(7f, 9f) * 0.16f + N(17f, 21f) * 0.07f;
        float r = Mathf.Sqrt(x * x + y * y) + borde;

        // Radios de cada capa
        float hondo = grande ? 0.24f : 0.20f, musculo = grande ? 0.50f : 0.33f, grasa = musculo + 0.05f, piel = grasa + 0.06f;
        float fibras = Mathf.PerlinNoise(x * 5f + y * 2f + 90f, y * 26f - x * 9f + 90f);
        float fino = N(24f, 47f) + 0.5f;

        Color cSangre = Color.Lerp(new Color(0.13f, 0.004f, 0.004f), new Color(0.24f, 0.012f, 0.010f), fino);
        Color cPiel = new Color(0.20f, 0.02f, 0.018f);
        Color cGrasa = Color.Lerp(new Color(0.45f, 0.20f, 0.11f), new Color(0.33f, 0.06f, 0.04f), fino);
        Color cMusculo = Color.Lerp(new Color(0.15f, 0.008f, 0.008f), new Color(0.42f, 0.045f, 0.035f), fibras);
        Color cHondo = Color.Lerp(new Color(0.02f, 0.001f, 0.001f), new Color(0.07f, 0.004f, 0.004f), fino);

        float Paso(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
        Color c = Color.Lerp(cHondo, cMusculo, Paso(hondo - 0.10f, hondo + 0.03f, r));
        altura = Mathf.Lerp(0f, 0.55f + fibras * 0.12f, Paso(hondo - 0.16f, hondo + 0.05f, r));
        c = Color.Lerp(c, cGrasa, Paso(musculo - 0.03f, musculo + 0.01f, r));
        c = Color.Lerp(c, cPiel, Paso(grasa - 0.02f, grasa + 0.02f, r));
        altura = Mathf.Lerp(altura, 1.05f, Paso(musculo - 0.07f, grasa, r));
        altura = Mathf.Lerp(altura, 0.85f, Paso(piel - 0.02f, piel + 0.14f, r));
        c = Color.Lerp(c, cSangre, Paso(piel - 0.03f, piel + 0.04f, r));

        if (grande)
        {
            // Hueso cruzado en el fondo, partido por la mitad
            float a = x * 0.92f + y * 0.39f, b = -x * 0.39f + y * 0.92f + N(5f, 70f) * 0.06f;
            float grueso = 0.125f + N(4f, 33f) * 0.05f;
            float grieta = Mathf.Abs(a - 0.05f - N(12f, 88f) * 0.22f);
            float dentro = (1f - Paso(grueso - 0.03f, grueso + 0.01f, Mathf.Abs(b))) * (1f - Paso(0.36f, 0.44f, r)) * Paso(0.015f, 0.045f, grieta);
            Color cHueso = Color.Lerp(new Color(0.62f, 0.50f, 0.36f), new Color(0.38f, 0.12f, 0.08f), Mathf.Clamp01(fino * 1.3f - 0.35f));
            c = Color.Lerp(c, cHueso, dentro);
            altura = Mathf.Lerp(altura, 0.75f - (b * b) / (grueso * grueso) * 0.25f, dentro);
        }

        // Fuera de la herida, sangre que se va perdiendo; nada en el borde del cuadro
        float mancha = 1f - Paso(piel + 0.02f, piel + (grande ? 0.30f : 0.36f), r + N(11f, 5f) * 0.25f);
        float cuadro = 1f - Paso(0.85f, 0.98f, Mathf.Sqrt(x * x + y * y));
        c.a = Mathf.Clamp01(mancha) * cuadro * (r < piel + 0.03f ? 1f : 0.85f);
        return c;
    }

    // Bola de carne deformada, de unos 3 cm, con fisica
    private static GameObject PrefabGrumo(Material carne)
    {
        const string rutaMalla = CarpetaArte + "/Grumo.asset";
        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var fuente = esfera.GetComponent<MeshFilter>().sharedMesh;
        var v = fuente.vertices;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 n = v[i].normalized;
            float b = Mathf.PerlinNoise(n.x * 2.3f + n.z * 1.1f + 20f, n.y * 2.3f - n.z * 1.7f + 20f);
            v[i] = n * (0.010f + 0.013f * b);
        }
        Object.DestroyImmediate(esfera);
        var malla = AssetDatabase.LoadAssetAtPath<Mesh>(rutaMalla);
        bool nueva = malla == null;
        if (nueva) malla = new Mesh { name = "Grumo" };
        malla.Clear();
        malla.vertices = v;
        malla.uv = fuente.uv;
        malla.triangles = fuente.triangles;
        malla.RecalculateNormals();
        malla.RecalculateBounds();
        if (nueva) AssetDatabase.CreateAsset(malla, rutaMalla);

        var go = new GameObject("Grumo");
        int capa = LayerMask.NameToLayer("Ragdoll");
        if (capa >= 0) go.layer = capa;
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        go.AddComponent<MeshRenderer>().sharedMaterial = carne;
        go.AddComponent<BoxCollider>().size = Vector3.one * 0.028f;     // caja: no rueda
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.03f;
        rb.angularDamping = 2f;
        rb.linearDamping = 0.2f;
        return Guardar(go, CarpetaRes + "/Grumo.prefab");
    }

    // Carne: manchas de rojo oscuro con vetas de grasa. Se repite sin costura
    // (se mezcla con su copia desplazada).
    private static Texture2D TexturaCarne(int lado)
    {
        var t = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                float u = (float)x / lado, v = (float)y / lado;
                float manchas = Repetido(u, v, 7f, 0f);
                float fino = Repetido(u, v, 26f, 40f);
                float veta = 1f - Mathf.Abs(Repetido(u, v, 9f, 80f) - 0.5f) * 2f;
                Color c = Color.Lerp(new Color(0.20f, 0.015f, 0.015f), new Color(0.52f, 0.07f, 0.06f), manchas * 0.65f + fino * 0.35f);
                c = Color.Lerp(c, new Color(0.70f, 0.42f, 0.30f), Mathf.Clamp01((veta - 0.93f) / 0.07f) * 0.55f);
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    private static float Repetido(float u, float v, float f, float d)
    {
        float N(float a, float b) => Mathf.PerlinNoise(a * f + d + 50f, b * f + d + 50f);
        return Mathf.Clamp01(Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1f, v), u),
                                        Mathf.Lerp(N(u, v - 1f), N(u - 1f, v - 1f), u), v));
    }

    // Gota: circulo blanco con el borde suave (el color lo pone la particula)
    private static Texture2D TexturaGota(int lado)
    {
        var t = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
        float c = (lado - 1) * 0.5f;
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01((1f - d) / 0.35f);
                a = a * a * (3f - 2f * a);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    // ------------------------------------------------------------------

    private static int MallasLegibles()
    {
        var rutas = new HashSet<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Posuying" }))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (go == null || go.GetComponent<EnemyBehaviour>() == null) continue;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null && !smr.sharedMesh.isReadable)
                    rutas.Add(AssetDatabase.GetAssetPath(smr.sharedMesh));
        }
        int n = 0;
        foreach (var ruta in rutas)
        {
            if (AssetImporter.GetAtPath(ruta) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
                n++;
                Debug.Log("[Gore] Read/Write activado: " + ruta);
            }
            else Debug.LogWarning("[Gore] No puedo activar Read/Write en " + ruta + " (no es un modelo importado)");
        }
        return n;
    }

    private static Material Mat(string nombre, Shader shader, System.Action<Material> ajustar)
    {
        string ruta = CarpetaMat + "/" + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, ruta); }
        else m.shader = shader;
        ajustar(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D GuardarTextura(Texture2D t, string ruta, TextureWrapMode borde)
    {
        File.WriteAllBytes(ruta, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(ruta);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.alphaIsTransparency = borde == TextureWrapMode.Clamp;
        imp.mipmapEnabled = true;
        imp.wrapMode = borde;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    private static GameObject Guardar(GameObject go, string ruta)
    {
        var p = PrefabUtility.SaveAsPrefabAsset(go, ruta);
        Object.DestroyImmediate(go);
        return p;
    }

    private static void Carpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        Carpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
