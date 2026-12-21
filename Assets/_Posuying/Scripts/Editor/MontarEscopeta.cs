using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Posuying > Armas > Montar escopeta
//
// Deja la escopeta lista a partir del FBX (FuentesArte/Armas/crear_escopeta.py):
// materiales, objeto del inventario y el arma en la mano derecha del jugador,
// apagada, junto a la pistola. Se puede repetir: rehace lo mismo.
// Los ajustes que se cambien a mano en el componente Escopeta se conservan.
public static class MontarEscopeta
{
    private const string Carpeta = "Assets/_Posuying/Arte/Armas/Escopeta";
    private const string Fbx = Carpeta + "/Escopeta.fbx";
    private const string Jugador = "Assets/_Posuying/Prefabs/Jugador/Player.prefab";
    private const string Items = "Assets/_Posuying/Datos/Items";

    [MenuItem("Posuying/Armas/Montar escopeta")]
    public static void Montar()
    {
        var modelo = Modelo();
        Icono(modelo);
        var item = Objeto(modelo);
        EnElJugador(item);
        EnElSuelo(item, modelo);
        AssetDatabase.SaveAssets();
        Debug.Log("[Escopeta] Montada en el jugador y en el inventario");
    }

    private static GameObject Modelo()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        string rutaTex = Carpeta + "/Escopeta_Color.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(rutaTex);
        ti.alphaIsTransparency = false;         // el alfa es el brillo
        ti.maxTextureSize = 1024;
        ti.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaTex);

        Material Mat(string nombre, System.Action<Material> ajustar)
        {
            string ruta = Carpeta + "/" + nombre + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m != null) return m;            // ya esta: no pisar retoques
            m = new Material(lit);
            ajustar(m);
            AssetDatabase.CreateAsset(m, ruta);
            return m;
        }
        void ConTextura(Material m, float metal, float brillo)
        {
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", brillo);
            m.SetFloat("_SmoothnessTextureChannel", 1f);    // en el alfa del color
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        imp.bakeAxisConversion = true;
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        void Remap(string n, Material m) => imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), m);
        Remap("Escopeta_Metal", Mat("Escopeta_Metal", m => ConTextura(m, 0.75f, 0.6f)));
        Remap("Escopeta_Madera", Mat("Escopeta_Madera", m => ConTextura(m, 0f, 0.45f)));
        Remap("Escopeta_Laton", Mat("Escopeta_Laton", m =>
        {
            m.SetColor("_BaseColor", new Color(0.72f, 0.52f, 0.22f));
            m.SetFloat("_Metallic", 0.8f);
            m.SetFloat("_Smoothness", 0.6f);
        }));
        Remap("Escopeta_Cartucho", Mat("Escopeta_Cartucho", m =>
        {
            m.SetColor("_BaseColor", new Color(0.45f, 0.03f, 0.02f));
            m.SetFloat("_Smoothness", 0.35f);
        }));
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
    }

    // Foto del modelo de lado, con fondo transparente, para el inventario
    private static void Icono(GameObject modelo)
    {
        string ruta = Carpeta + "/Icono_Escopeta.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(ruta) != null) return;
        var raiz = new GameObject("Foto");
        raiz.transform.position = new Vector3(0f, 900f, 0f);
        var m = Object.Instantiate(modelo, raiz.transform);
        m.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
        var caja = new Bounds(m.GetComponentInChildren<Renderer>().bounds.center, Vector3.zero);
        foreach (var r in m.GetComponentsInChildren<Renderer>()) caja.Encapsulate(r.bounds);
        void Luz(Vector3 donde, float fuerza)
        {
            var l = new GameObject("Luz").AddComponent<Light>();
            l.transform.SetParent(raiz.transform);
            l.transform.position = caja.center + donde;
            l.type = LightType.Point;
            l.range = 5f;
            l.intensity = fuerza;
        }
        Luz(new Vector3(1f, 0.9f, 0.4f), 6f);
        Luz(new Vector3(0.8f, -0.4f, -0.6f), 2f);
        var c = new GameObject("Camara").AddComponent<Camera>();
        c.transform.SetParent(raiz.transform);
        c.transform.SetPositionAndRotation(caja.center + Vector3.right * 2f, Quaternion.LookRotation(Vector3.left));
        c.orthographic = true;
        c.orthographicSize = Mathf.Max(caja.extents.y, caja.extents.z) * 1.08f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.clear;
        c.farClipPlane = 4f;
        var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(ruta, t.EncodeToPNG());
        Object.DestroyImmediate(raiz);
        rt.Release();
        AssetDatabase.ImportAsset(ruta);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
    }

    private static ItemData Objeto(GameObject modelo)
    {
        string ruta = Items + "/Item_Escopeta.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(ruta);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            item.itemName = "Escopeta";
            item.type = ItemType.Weapon;
            item.maxStack = 1;
            item.tamanoSuelo = 0.6f;
            item.rotacionSuelo = new Vector3(-20f, 90f, 0f);
            item.colorLuzSuelo = new Color(1f, 0.62f, 0.25f, 1f);
            AssetDatabase.CreateAsset(item, ruta);
        }
        item.modeloSuelo = modelo;
        var icono = AssetDatabase.LoadAssetAtPath<Sprite>(Carpeta + "/Icono_Escopeta.png");
        if (icono != null) item.icon = icono;
        EditorUtility.SetDirty(item);

        // Al final de la lista: el orden es el numero que viaja por la red
        var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<ItemDatabase>(Items + "/ItemDatabase.asset"));
        var lista = so.GetIterator();
        while (lista.NextVisible(true)) if (lista.isArray && lista.propertyType == SerializedPropertyType.Generic) break;
        bool esta = false;
        for (int i = 0; i < lista.arraySize; i++) esta |= lista.GetArrayElementAtIndex(i).objectReferenceValue == item;
        if (!esta)
        {
            lista.arraySize++;
            lista.GetArrayElementAtIndex(lista.arraySize - 1).objectReferenceValue = item;
            so.ApplyModifiedProperties();
        }
        return item;
    }

    // Prefab para dejarla colocada en el mapa: se recoge al pasar por encima
    private static void EnElSuelo(ItemData item, GameObject modelo)
    {
        const string ruta = "Assets/_Posuying/Prefabs/Objetos/Recoger_Escopeta.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ruta) != null) return;    // no pisar retoques
        var go = new GameObject("Recoger_Escopeta");
        go.layer = LayerMask.NameToLayer("Ignore Raycast");     // que no pare disparos
        go.AddComponent<Unity.Netcode.NetworkObject>();
        var zona = go.AddComponent<SphereCollider>();
        zona.isTrigger = true;
        zona.radius = 0.9f;
        zona.center = Vector3.up * 0.5f;
        go.AddComponent<ItemPickup>().item = item;

        // Tumbada en el suelo, de lado
        var m = (GameObject)PrefabUtility.InstantiatePrefab(modelo, go.transform);
        m.transform.localRotation = Quaternion.Euler(0f, 35f, 90f);
        m.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = go.layer;

        var luz = new GameObject("Luz").AddComponent<Light>();
        luz.transform.SetParent(go.transform, false);
        luz.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        luz.type = LightType.Point;
        luz.color = item.colorLuzSuelo;
        luz.range = 2.5f;
        luz.intensity = 1.2f;
        PrefabUtility.SaveAsPrefabAsset(go, ruta);
        Object.DestroyImmediate(go);
    }

    private static void EnElJugador(ItemData item)
    {
        var raiz = PrefabUtility.LoadPrefabContents(Jugador);
        try
        {
            var pistola = raiz.GetComponentInChildren<Handgun>(true);
            Transform mano = pistola.transform.parent;

            var vieja = mano.Find("Escopeta");
            GameObject arma;
            bool nueva = vieja == null;
            if (nueva)
            {
                arma = new GameObject("Escopeta");
                arma.transform.SetParent(mano, false);
                arma.transform.localPosition = pistola.transform.localPosition;
                arma.transform.localRotation = pistola.transform.localRotation;
                arma.transform.localScale = pistola.transform.localScale;
                // Algo mas baja y adelantada: que la culata quede en el puno
                arma.transform.localPosition = mano.InverseTransformPoint(arma.transform.TransformPoint(new Vector3(0f, -0.028f, 0.045f)));
            }
            else
            {
                arma = vieja.gameObject;
                foreach (Transform h in arma.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(h.gameObject);
            }
            arma.SetActive(false);

            var modelo = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx), arma.transform);
            modelo.name = "Modelo";
            modelo.transform.localPosition = Vector3.zero;
            modelo.transform.localRotation = Quaternion.identity;
            modelo.transform.localScale = Vector3.one;
            foreach (var t in arma.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = pistola.gameObject.layer;
            var partes = modelo.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);

            // La boca mira hacia delante aunque el FBX la gire
            var boca = new GameObject("Boca_Fogonazo").transform;
            boca.SetParent(partes["Canones"], false);
            boca.SetPositionAndRotation(partes["Boca"].position, arma.transform.rotation);

            var luz = new GameObject("Luz_Fogonazo").AddComponent<Light>();
            luz.transform.SetParent(boca, false);
            luz.transform.localPosition = new Vector3(0f, 0f, 0.15f);
            luz.type = LightType.Point;
            luz.color = new Color(1f, 0.72f, 0.38f);
            luz.range = 14f;
            luz.enabled = false;

            var e = arma.GetComponent<Escopeta>();
            if (e == null) e = arma.AddComponent<Escopeta>();
            var de = new SerializedObject(pistola);
            var a = new SerializedObject(e);
            if (nueva)
            {
                // Lo mismo que la pistola, y luego lo que cambia
                var p = de.GetIterator();
                bool dentro = true;
                while (p.NextVisible(dentro))
                {
                    dentro = false;
                    if (p.name != "m_Script" && a.FindProperty(p.name) != null) a.CopyFromSerializedProperty(p);
                }
                void F(string n, float v) => a.FindProperty(n).floatValue = v;
                F("hipSpread", 4.2f);
                F("aimSpread", 2.6f);
                F("spreadPerShot", 1.5f);
                F("effectiveRange", 5f);
                F("minDamageMultiplier", 0.08f);
                F("aimFieldOfView", 54f);
                F("muzzleLightIntensity", 14f);
                F("muzzleLightTime", 0.07f);
            }
            a.FindProperty("objetoInventario").objectReferenceValue = item;
            a.FindProperty("muzzle").objectReferenceValue = boca;
            a.FindProperty("barrelLocation").objectReferenceValue = boca;
            a.FindProperty("muzzleLight").objectReferenceValue = luz;
            a.FindProperty("canones").objectReferenceValue = partes["Canones"];
            var c = a.FindProperty("cartuchos");
            c.arraySize = 2;
            c.GetArrayElementAtIndex(0).objectReferenceValue = partes["Cartucho_1"].gameObject;
            c.GetArrayElementAtIndex(1).objectReferenceValue = partes["Cartucho_2"].gameObject;
            a.ApplyModifiedPropertiesWithoutUndo();

            // Apuntar mirando por encima de los canones: su punto es otro que el de la pistola
            Transform cam = raiz.GetComponentInChildren<Camera>(true).transform;
            Transform apuntar = cam.Find("Aim Point Escopeta");
            if (apuntar == null)
            {
                apuntar = new GameObject("Aim Point Escopeta").transform;
                apuntar.SetParent(cam, false);
                apuntar.localPosition = new Vector3(-0.268f, -0.14f, 0.153f);
            }
            a.FindProperty("aimPosition").objectReferenceValue = apuntar;

            void Sonido(string campo, string evento)
            {
                foreach (var g in AssetDatabase.FindAssets("t:WwiseEventReference"))
                {
                    var r = AssetDatabase.LoadAssetAtPath<WwiseEventReference>(AssetDatabase.GUIDToAssetPath(g));
                    if (r == null || r.ObjectName != evento) continue;
                    a.FindProperty(campo + ".WwiseObjectReference").objectReferenceValue = r;
                    return;
                }
                Debug.LogWarning("[Escopeta] No encuentro el evento de Wwise " + evento);
            }
            Sonido("shotEvent", "Play_Escopeta_Disparo");
            Sonido("reloadEvent", "Play_Escopeta_Recarga");
            Sonido("dryFireEvent", "Play_Escopeta_Seco");
            Sonido("sacarEvent", "Play_Escopeta_Sacar");
            a.ApplyModifiedPropertiesWithoutUndo();

            if (raiz.GetComponent<CambioArma>() == null) raiz.AddComponent<CambioArma>();

            PrefabUtility.SaveAsPrefabAsset(raiz, Jugador);
        }
        finally { PrefabUtility.UnloadPrefabContents(raiz); }

        // Al guardar desde aqui, Netcode apunta un identificador de red que no es el
        // del prefab; al importarlo lo recalcula bien. Se guarda otra vez con ese.
        var guardado = AssetDatabase.LoadAssetAtPath<GameObject>(Jugador);
        EditorUtility.SetDirty(guardado.GetComponent<Unity.Netcode.NetworkObject>());
        PrefabUtility.SavePrefabAsset(guardado);
    }
}
