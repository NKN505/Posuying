using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Posuying > Partida > Montar Twitch
//
//   - Pone ModoTwitch en el objeto de MatchManager de la escena de juego.
//   - Baja la barra de vida de los comunes a la misma distancia de la cabeza que en los
//     especiales: estaba a mas de metro y medio, y el nombre del chat va encima.
//
// Se puede repetir: lo que ya esta bien no se toca.
public static class MontarTwitch
{
    private const string Escena = "Assets/_Posuying/Escenas/Mapa/Mapa.unity";
    private static readonly string[] Comunes = { "EnemigoComun", "EnemigoLento", "EnemigoNormal", "EnemigoRapido", "EnemigoSaltarin" };
    private const float SobreLaCabeza = 0.65f;

    [MenuItem("Posuying/Partida/Montar Twitch")]
    public static void Montar()
    {
        var info = new StringBuilder("[Twitch] ");
        foreach (string nombre in Comunes)
        {
            string ruta = "Assets/_Posuying/Prefabs/Enemigos/" + nombre + ".prefab";
            var raiz = PrefabUtility.LoadPrefabContents(ruta);
            var barra = raiz.GetComponentInChildren<EnemyHealthBar>(true);
            Transform cabeza = null;
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
                if (cabeza == null && t.name.ToLowerInvariant().EndsWith("head")) cabeza = t;
            if (barra == null || cabeza == null) info.Append(nombre + ": sin barra o cabeza. ");
            else
            {
                float antes = barra.transform.position.y, y = cabeza.position.y + SobreLaCabeza;
                if (Mathf.Abs(antes - y) > 0.05f)
                {
                    barra.transform.position = new Vector3(barra.transform.position.x, y, barra.transform.position.z);
                    PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
                }
                info.Append(nombre + ": " + antes.ToString("0.00") + " -> " + y.ToString("0.00") + ". ");
            }
            PrefabUtility.UnloadPrefabContents(raiz);
        }

        var escena = EditorSceneManager.GetActiveScene();
        if (escena.path != Escena) escena = EditorSceneManager.OpenScene(Escena);
        var partida = Object.FindFirstObjectByType<MatchManager>(FindObjectsInactive.Include);
        if (partida == null) info.Append("No hay MatchManager en la escena.");
        else if (partida.GetComponent<ModoTwitch>() == null)
        {
            partida.gameObject.AddComponent<ModoTwitch>();
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
            info.Append("ModoTwitch puesto en " + partida.name + ".");
        }
        Debug.Log(info.ToString());
    }
}
