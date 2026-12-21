using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Posuying > Enemigos > Montar director de especiales
//
// Crea (o rehace) en la escena abierta el objeto "DirectorEspeciales" con el
// reparto por tercios que acordamos con el documento de enemigos:
//   1.er tercio, percepcion individual: Acechador, Garrador, Nemesis
//   2.o tercio, combate y posicion:     Cobarde, Tanque
//   3.er tercio, sistema combinado:     Hunter, PsychoKiller, Alertador
// (el comun persistente del 2.o tercio ya lo pone la horda).
// Los numeros son un punto de partida para probar: se retocan en el Inspector.
public static class MontarDirectorEspeciales
{
    private const string Carpeta = "Assets/_Posuying/Prefabs/Enemigos/";

    [MenuItem("Posuying/Enemigos/Montar director de especiales")]
    public static void Montar()
    {
        var director = Object.FindFirstObjectByType<DirectorEspeciales>();
        if (director == null)
        {
            var go = new GameObject("DirectorEspeciales");
            Undo.RegisterCreatedObjectUndo(go, "Director de especiales");
            director = go.AddComponent<DirectorEspeciales>();
        }
        Undo.RecordObject(director, "Director de especiales");

        director.tipos = new[]
        {
            //    nombre          prefab               tercio max extra total retraso intervalo sigue
            Tipo("Acechador",    "EnemigoAcechador",    1,    1,  0.5f, 0,    25f,    60f,  false),
            Tipo("Garrador",     "EnemigoGarrador",     1,    1,  0.5f, 0,    45f,    70f,  false),
            Tipo("Nemesis",      "EnemigoNemesis",      1,    1,  0f,   1,    90f,    0f,   true),
            Tipo("Cobarde",      "EnemigoCobarde",      2,    2,  0.5f, 0,    20f,    40f,  false),
            Tipo("Tanque",       "EnemigoTanque",       2,    1,  0f,   1,    60f,    0f,   false),
            Tipo("Hunter",       "EnemigoHunter",       3,    2,  0.5f, 0,    15f,    45f,  false),
            Tipo("PsychoKiller", "EnemigoPsychoKiller", 3,    1,  0f,   0,    40f,    80f,  false),
            Tipo("Alertador",    "EnemigoAlertador",    3,    1,  0.5f, 0,    30f,    60f,  false),
        };

        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        Selection.activeObject = director.gameObject;

        int faltan = 0;
        foreach (var t in director.tipos) if (t.prefab == null) faltan++;
        Debug.Log("[Especiales] Director montado con " + director.tipos.Length + " tipos" +
                  (faltan > 0 ? " (FALTAN " + faltan + " prefabs, mira la lista)" : "") + ". Guarda la escena.");
    }

    private static DirectorEspeciales.TipoEspecial Tipo(string nombre, string prefab, int tercio, int max,
        float extra, int total, float retraso, float intervalo, bool sigue)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Carpeta + prefab + ".prefab");
        if (go == null) Debug.LogWarning("[Especiales] No encuentro " + Carpeta + prefab + ".prefab");
        return new DirectorEspeciales.TipoEspecial
        {
            nombre = nombre,
            prefab = go != null ? go.GetComponent<EnemyBehaviour>() : null,
            tercio = tercio,
            maxVivos = max,
            extraPorJugador = extra,
            totalPorPartida = total,
            retrasoInicial = retraso,
            intervalo = intervalo,
            vida = 0f,
            siguealEquipo = sigue,
        };
    }
}
