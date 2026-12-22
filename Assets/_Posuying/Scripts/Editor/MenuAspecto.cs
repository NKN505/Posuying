using System.IO;
using UnityEditor;
using UnityEngine;

// Posuying > Aspecto: enciende y apaga el aspecto provisional (AspectoVisual.cs).
// Tambien ajusta las sombras de contacto (SSAO) de PC_Renderer, que no se pueden
// cambiar desde un Volume.
public static class MenuAspecto
{
    private const string Ruta = "Assets/_Posuying/Resources/Aspecto/AjustesAspecto.asset";

    [MenuItem("Posuying/Aspecto/Activar", priority = 1)]
    public static void Activar() { Poner(true); }

    [MenuItem("Posuying/Aspecto/Desactivar (como antes)", priority = 2)]
    public static void Desactivar() { Poner(false); }

    [MenuItem("Posuying/Aspecto/Ajustar valores", priority = 20)]
    public static void Ajustar() { Selection.activeObject = Asset(); }

    private static AjustesAspecto Asset()
    {
        var a = AssetDatabase.LoadAssetAtPath<AjustesAspecto>(Ruta);
        if (a != null) return a;
        Directory.CreateDirectory(Path.GetDirectoryName(Ruta));
        AssetDatabase.Refresh();
        a = ScriptableObject.CreateInstance<AjustesAspecto>();
        AssetDatabase.CreateAsset(a, Ruta);
        return a;
    }

    private static void Poner(bool activo)
    {
        var a = Asset();
        a.activo = activo;
        EditorUtility.SetDirty(a);
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/PC_Renderer.asset"))
        {
            if (o == null || o.name != "ScreenSpaceAmbientOcclusion") continue;
            var so = new SerializedObject(o);
            so.FindProperty("m_Settings.Intensity").floatValue = activo ? 0.9f : 0.4f;
            so.FindProperty("m_Settings.Radius").floatValue = activo ? 0.45f : 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(o);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Aspecto] " + (activo ? "Activado" : "Desactivado") + ".");
    }
}
