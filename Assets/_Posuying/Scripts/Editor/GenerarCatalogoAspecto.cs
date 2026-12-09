using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Posuying > Personaje > Generar catalogo de aspecto
//
// Monta Resources/Personaje/CatalogoAspecto con lo que trae el modelo del jugador:
//   - un material por traje (las texturas del genSWAT: SWAT, DeltaForce,
//     Military, Mercenary y North) en Materiales/Jugador/Trajes;
//   - un retrato de cada traje para la taquilla (Arte/UI/Trajes);
//   - los colores del uniforme (los de antes, en el mismo orden);
//   - las poses de reposo de la sala.
// Y deja apuntados en el prefab del jugador los renderers de su cuerpo.
//
// Si se cambia el modelo del jugador, se adapta la lista "Trajes" de aqui abajo
// (texturas del modelo nuevo) y se vuelve a ejecutar.
public static class GenerarCatalogoAspecto
{
    private const string RutaCatalogo = "Assets/_Posuying/Resources/Personaje/CatalogoAspecto.asset";
    private const string CarpetaMateriales = "Assets/_Posuying/Materiales/Jugador/Trajes";
    private const string CarpetaRetratos = "Assets/_Posuying/Arte/UI/Trajes";
    private const string MaterialBase = "Assets/_Posuying/Materiales/Jugador/Jugador_Cuerpo_Military.mat";
    private const string Texturas = "Assets/Terceros/Personajes/genSWAT/Textures/";
    private const string PrefabJugador = "Assets/_Posuying/Prefabs/Jugador/Player.prefab";

    private static readonly string[] Poses =
    {
        "Assets/Terceros/Animaciones/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@Idle01.fbx",
        "Assets/Terceros/Animaciones/Kevin Iglesias/Human Animations/Animations/Male/Idles/HumanM@Idle02.fbx",
    };

    private struct DefTraje
    {
        public string id, nombre, difusa, normal;
        public DefTraje(string id, string nombre, string difusa, string normal)
        { this.id = id; this.nombre = nombre; this.difusa = difusa; this.normal = normal; }
    }

    // El primero es el de siempre (y el que se pone por defecto): su material es el base, tal cual
    private static readonly DefTraje[] Trajes =
    {
        new DefTraje("militar",    "Militar",    null, null),
        new DefTraje("swat",       "SWAT",       "SWAT/SWAT_D",             "SWAT/SWAT_NM"),
        new DefTraje("delta",      "Desierto",   "DeltaForce/DeltaForce_D", "DeltaForce/DeltaForce_NM"),
        new DefTraje("mercenario", "Mercenario", "Mercenary/MERC_D",        "Mercenary/MERC_NM"),
        new DefTraje("norte",      "Norte",      "North/North_D",           "North/North_NM"),
    };

    [MenuItem("Posuying/Personaje/Generar catálogo de aspecto")]
    public static void Generar()
    {
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialBase);
        if (baseMat == null) { Debug.LogError("[Aspecto] No encuentro " + MaterialBase); return; }

        Carpeta(CarpetaMateriales);
        Carpeta(CarpetaRetratos);
        Carpeta(Path.GetDirectoryName(RutaCatalogo).Replace('\\', '/'));

        var catalogo = AssetDatabase.LoadAssetAtPath<CatalogoAspecto>(RutaCatalogo);
        bool nuevo = catalogo == null;
        if (nuevo) catalogo = ScriptableObject.CreateInstance<CatalogoAspecto>();

        // ---- Trajes ----
        var trajes = new List<CatalogoAspecto.Traje>();
        foreach (var def in Trajes)
        {
            Material m = def.difusa == null ? baseMat : MaterialTraje(baseMat, def);
            trajes.Add(new CatalogoAspecto.Traje { id = def.id, nombre = def.nombre, material = m });
        }

        // ---- Colores (los mismos que antes y en el mismo orden: se respeta lo que ya habia elegido cada uno) ----
        catalogo.colores = new[]
        {
            Tono("original", "Original", new Color(1f, 1f, 1f)),
            Tono("rojo",     "Rojo",     new Color(0.95f, 0.45f, 0.40f)),
            Tono("azul",     "Azul",     new Color(0.45f, 0.62f, 0.98f)),
            Tono("verde",    "Verde",    new Color(0.50f, 0.90f, 0.50f)),
            Tono("amarillo", "Arena",    new Color(0.98f, 0.88f, 0.42f)),
            Tono("morado",   "Morado",   new Color(0.74f, 0.52f, 0.95f)),
            Tono("naranja",  "Naranja",  new Color(1.00f, 0.66f, 0.36f)),
            Tono("negro",    "Noche",    new Color(0.35f, 0.35f, 0.38f)),
        };

        // ---- Poses de la sala ----
        var poses = new List<AnimationClip>();
        foreach (var ruta in Poses)
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ruta))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) { poses.Add(c); break; }
        catalogo.posesSala = poses.ToArray();

        // ---- Retratos ----
        var jugador = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabJugador);
        AnimationClip pose = poses.Count > 0 ? poses[0] : null;
        foreach (var t in trajes)
        {
            t.icono = Retrato(jugador, t.material, pose, CarpetaRetratos + "/Traje_" + t.id + ".png");
            t.muestra = t.icono != null ? ColorMedio(t.icono) : UnityEngine.Color.gray;
        }
        catalogo.trajes = trajes.ToArray();
        if (catalogo.accesorios == null) catalogo.accesorios = new CatalogoAspecto.Accesorio[0];

        if (nuevo) AssetDatabase.CreateAsset(catalogo, RutaCatalogo);
        EditorUtility.SetDirty(catalogo);

        ApuntarCuerpoEnJugador(jugador);
        AssetDatabase.SaveAssets();
        Debug.Log("[Aspecto] Catalogo listo: " + trajes.Count + " trajes, " + catalogo.colores.Length +
                  " colores, " + poses.Count + " poses de sala.");
        Selection.activeObject = catalogo;
    }

    private static CatalogoAspecto.ColorUniforme Tono(string id, string nombre, Color c) =>
        new CatalogoAspecto.ColorUniforme { id = id, nombre = nombre, color = c };

    // Copia del material base (mismo sombreador y ajustes) con las texturas del traje
    private static Material MaterialTraje(Material baseMat, DefTraje def)
    {
        string ruta = CarpetaMateriales + "/Traje_" + def.nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(baseMat); AssetDatabase.CreateAsset(m, ruta); }
        else m.CopyPropertiesFromMaterial(baseMat);

        m.name = "Traje_" + def.nombre;
        var difusa = AssetDatabase.LoadAssetAtPath<Texture>(Texturas + def.difusa + ".tif");
        m.SetTexture("_BaseMap", difusa);
        m.SetTexture("_MainTex", difusa);   // la copia del nombre antiguo, para lo que la lea
        m.SetColor("_BaseColor", UnityEngine.Color.white);

        string rutaNormal = Texturas + def.normal + ".tif";
        var importador = AssetImporter.GetAtPath(rutaNormal) as TextureImporter;
        if (importador != null && importador.textureType == TextureImporterType.NormalMap)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture>(rutaNormal));
            m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // Retrato de medio cuerpo, de tres cuartos, con fondo transparente
    private static Texture2D Retrato(GameObject prefab, Material traje, AnimationClip pose, string ruta)
    {
        if (prefab == null) return null;
        const int W = 256, H = 320;
        var escena = EditorSceneManager.NewPreviewScene();
        var temporales = new List<Object>();
        try
        {
            Luz(escena, new Vector3(20f, 155f, 0f), new Color(1f, 0.93f, 0.85f), 1.5f);
            Luz(escena, new Vector3(10f, 235f, 0f), new Color(0.55f, 0.65f, 0.85f), 0.55f);
            Luz(escena, new Vector3(15f, 20f, 0f), new Color(0.75f, 0.85f, 1f), 1.4f);

            var go = (GameObject)Object.Instantiate(prefab);
            EditorSceneManager.MoveGameObjectToScene(go, escena);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 20f, 0f));
            var camaraPropia = go.GetComponentInChildren<Camera>(true);
            if (camaraPropia != null) camaraPropia.gameObject.SetActive(false);
            foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
            if (pose != null) pose.SampleAnimation(go, 0.4f);
            var lod = go.GetComponent<LODGroup>();
            if (lod != null) lod.ForceLOD(0);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("genSWAT") && traje != null) r.sharedMaterial = traje;

            // Encuadre: de la cintura a la cabeza
            var animator = go.GetComponent<Animator>();
            Vector3 cabeza = animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.Head).position : new Vector3(0f, 1.65f, 0f);
            // El hueso de la cabeza esta en la nuca: el casco sube unos 20 cm mas
            Vector3 mirar = new Vector3(cabeza.x, cabeza.y - 0.24f, cabeza.z);

            var camGo = new GameObject("CamaraRetrato");
            EditorSceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            camGo.transform.position = mirar + new Vector3(0f, 0.04f, 3.1f);
            camGo.transform.LookAt(mirar);

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            temporales.Add(rt);
            cam.targetTexture = rt;
            cam.Render();
            var activa = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = activa;
            cam.targetTexture = null;
            File.WriteAllBytes(ruta, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(escena);
            foreach (var t in temporales) if (t is RenderTexture r) r.Release();
        }

        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
        var imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    private static void Luz(UnityEngine.SceneManagement.Scene escena, Vector3 giro, Color color, float intensidad)
    {
        var go = new GameObject("Luz");
        EditorSceneManager.MoveGameObjectToScene(go, escena);
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = color;
        l.intensity = intensidad;
        go.transform.rotation = Quaternion.Euler(giro);
    }

    // Color medio de lo opaco del retrato: la muestra si algun dia falta la imagen
    private static Color ColorMedio(Texture2D tex)
    {
        var rt = RenderTexture.GetTemporary(64, 80, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(tex, rt);
        var activa = RenderTexture.active;
        RenderTexture.active = rt;
        var leida = new Texture2D(64, 80, TextureFormat.RGBA32, false);
        leida.ReadPixels(new Rect(0, 0, 64, 80), 0, 0);
        RenderTexture.active = activa;
        RenderTexture.ReleaseTemporary(rt);

        Color suma = UnityEngine.Color.black;
        float peso = 0f;
        foreach (var c in leida.GetPixels())
        {
            if (c.a < 0.5f) continue;
            suma += c;
            peso += 1f;
        }
        Object.DestroyImmediate(leida);
        if (peso < 1f) return UnityEngine.Color.gray;
        var m = suma / peso;
        m.a = 1f;
        return m;
    }

    // Los renderers del cuerpo, apuntados en AspectoJugador (si no, los busca solo)
    private static void ApuntarCuerpoEnJugador(GameObject jugador)
    {
        if (jugador == null) return;
        var aspecto = jugador.GetComponent<AspectoJugador>();
        if (aspecto == null) return;

        var cuerpo = new List<Renderer>();
        foreach (var r in jugador.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.name.StartsWith("genSWAT")) cuerpo.Add(r);
        if (cuerpo.Count == 0) return;

        var so = new SerializedObject(aspecto);
        var lista = so.FindProperty("cuerpo");
        lista.arraySize = cuerpo.Count;
        for (int i = 0; i < cuerpo.Count; i++) lista.GetArrayElementAtIndex(i).objectReferenceValue = cuerpo[i];
        so.FindProperty("ranuraMaterial").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(jugador);
    }

    private static void Carpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        Carpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
