using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Pinar alrededor del mapa: que el mundo no se acabe en el borde jugable.
//
// Miles de pinos low-poly que cuestan muy poco:
//   - no son GameObjects: se dibujan en bloque con GPU instancing;
//   - solo los cercanos a la camara (con la bruma, a mas de ~48 m no se ve nada);
//   - de cerca el pino detallado y de lejos uno de muy pocas caras;
//   - sin sombras ni colisiones (estan fuera de la zona jugable).
//
// Se crea solo al cargar la escena del mapa, con los datos de Resources/Bosque
// (Posuying > Entorno > Generar bosque). No hay que poner nada en la escena.
public class Bosque : MonoBehaviour
{
    private const float DistanciaDetalle = 24f;   // a partir de aqui, el pino sencillo
    private const float AlcanceMaximo = 75f;      // tope aunque la camara vea mas lejos

    private static Bosque _instancia;

    private BosqueDatos _datos;
    private Matrix4x4[] _matrices;
    private List<Matrix4x4>[] _cerca, _lejos;
    private GameObject _suelo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Arrancar()
    {
        SceneManager.activeSceneChanged += (antes, ahora) => Revisar(ahora);
        Revisar(SceneManager.GetActiveScene());
    }

    private static void Revisar(Scene escena)
    {
        var datos = Resources.Load<BosqueDatos>("Bosque/BosqueDatos");
        bool toca = datos != null && datos.posicion != null && escena.name == datos.escena;

        if (!toca)
        {
            if (_instancia != null) Destroy(_instancia.gameObject);
            return;
        }
        if (_instancia != null) return;

        var go = new GameObject("Bosque");
        SceneManager.MoveGameObjectToScene(go, escena);   // se va con la escena
        _instancia = go.AddComponent<Bosque>();
        _instancia.Preparar(datos);
    }

    private void Preparar(BosqueDatos datos)
    {
        _datos = datos;

        int n = datos.posicion.Length;
        _matrices = new Matrix4x4[n];
        for (int i = 0; i < n; i++)
            _matrices[i] = Matrix4x4.TRS(datos.posicion[i], Quaternion.Euler(0f, datos.rumbo[i], 0f),
                                         Vector3.one * datos.escala[i]);

        int tipos = datos.pinosCerca.Length;
        _cerca = new List<Matrix4x4>[tipos];
        _lejos = new List<Matrix4x4>[tipos];
        for (int t = 0; t < tipos; t++)
        {
            _cerca[t] = new List<Matrix4x4>(512);
            _lejos[t] = new List<Matrix4x4>(2048);
        }

        if (datos.suelo != null)
        {
            _suelo = new GameObject("SueloBosque");
            _suelo.transform.SetParent(transform, false);
            _suelo.AddComponent<MeshFilter>().sharedMesh = datos.suelo;
            var r = _suelo.AddComponent<MeshRenderer>();
            r.sharedMaterial = datos.materialSuelo;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void OnDestroy()
    {
        if (_instancia == this) _instancia = null;
    }

    void LateUpdate()
    {
        Camera cam = CamaraPrincipal();
        if (cam == null || _datos == null) return;

        Vector3 c = cam.transform.position;
        Vector3 delante = cam.transform.forward;
        float alcance = Mathf.Min(cam.farClipPlane, AlcanceMaximo) + 8f;   // + lo que mide un pino
        float alcance2 = alcance * alcance;
        float detalle2 = DistanciaDetalle * DistanciaDetalle;

        for (int t = 0; t < _cerca.Length; t++) { _cerca[t].Clear(); _lejos[t].Clear(); }

        // Solo los trozos que caen dentro del alcance
        float tam = _datos.tamTrozo;
        int x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - alcance - _datos.origenTrozos.x) / tam));
        int x1 = Mathf.Min(_datos.trozosX - 1, Mathf.FloorToInt((c.x + alcance - _datos.origenTrozos.x) / tam));
        int z0 = Mathf.Max(0, Mathf.FloorToInt((c.z - alcance - _datos.origenTrozos.y) / tam));
        int z1 = Mathf.Min(_datos.trozosZ - 1, Mathf.FloorToInt((c.z + alcance - _datos.origenTrozos.y) / tam));

        for (int tz = z0; tz <= z1; tz++)
            for (int tx = x0; tx <= x1; tx++)
            {
                int trozo = tz * _datos.trozosX + tx;
                int fin = _datos.inicioTrozo[trozo + 1];
                for (int i = _datos.inicioTrozo[trozo]; i < fin; i++)
                {
                    Vector3 d = _datos.posicion[i] - c;
                    float d2 = d.x * d.x + d.z * d.z;
                    if (d2 > alcance2) continue;
                    // Detras de la camara (con margen por el tamano del pino): no se ve
                    if (d2 > 144f && Vector3.Dot(d, delante) < -10f) continue;

                    int tipo = _datos.tipo[i];
                    if (d2 < detalle2) _cerca[tipo].Add(_matrices[i]);
                    else _lejos[tipo].Add(_matrices[i]);
                }
            }

        var limites = new Bounds(c, new Vector3(alcance * 2f, 400f, alcance * 2f));
        for (int t = 0; t < _cerca.Length; t++)
        {
            Dibujar(_datos.pinosCerca[t], _cerca[t], limites);
            Dibujar(_datos.pinosLejos[t], _lejos[t], limites);
        }
    }

    // Submalla 0 = tronco, 1 = copa. De 1023 en 1023 (el tope por llamada en algunas plataformas)
    private void Dibujar(Mesh malla, List<Matrix4x4> lista, Bounds limites)
    {
        if (malla == null || lista.Count == 0) return;
        for (int sub = 0; sub < malla.subMeshCount && sub < 2; sub++)
        {
            if (malla.GetSubMesh(sub).indexCount == 0) continue;
            var rp = new RenderParams(sub == 0 ? _datos.tronco : _datos.hojas)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = limites,
                layer = 0
            };
            for (int inicio = 0; inicio < lista.Count; inicio += 1023)
                Graphics.RenderMeshInstanced(rp, malla, sub, lista, Mathf.Min(1023, lista.Count - inicio), inicio);
        }
    }

    // La camara que se esta viendo: la de mas prioridad que pinta la escena normal
    // (la del menu, la de la sala, la del jugador o la de espectador)
    private static Camera CamaraPrincipal()
    {
        Camera mejor = null;
        foreach (var c in Camera.allCameras)
        {
            if (c.targetTexture != null || (c.cullingMask & 1) == 0) continue;
            if (mejor == null || c.depth > mejor.depth) mejor = c;
        }
        return mejor;
    }
}
