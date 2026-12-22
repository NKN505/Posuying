using Unity.Netcode;
using UnityEngine;

// Pantalla de derrota: resultados y botones de reiniciar o volver al menu.
// (Vidas, abatido y reanimacion los pintan TeamHUD y HUD.)
//
// Se pone en cualquier objeto de la escena (por ejemplo el NetworkManager).
public class MatchHUD : MonoBehaviour
{
    private const float ReferenceHeight = 1080f;
    private float _desde = -1f;

    // Con el mando: A reinicia y B vuelve al menu. Con un segundo de margen, que quien
    // estaba jugando no lo pulse sin querer.
    void Update()
    {
        if (_desde < 0f || Time.unscaledTime - _desde < 1f || UIState.BlocksGameplay) return;
        if (Controles.BotonPulsado(BotonMando.Sur)) MatchManager.Instance.RestartMatchServerRpc();
        else if (Controles.BotonPulsado(BotonMando.Este)) VolverAlMenu();
    }

    private static void VolverAlMenu()
    {
        var session = FindFirstObjectByType<OnlineSession>();
        if (session != null && session.HasSession) session.LeaveOnlineGame();
        else NetworkManager.Singleton.Shutdown();
    }

    private static string ConBoton(string texto, BotonMando b) =>
        Controles.UsandoMando ? texto + "   <color=#A9A59F>" + Controles.NombreBoton(b) + "</color>" : texto;

    void OnGUI()
    {
        var nm = NetworkManager.Singleton;
        bool fin = nm != null && (nm.IsClient || nm.IsServer) && MatchManager.Instance != null &&
                   SalaEspera.EnJuego && MatchManager.Instance.MatchOver;
        if (!fin) { _desde = -1f; return; }
        if (_desde < 0f) _desde = Time.unscaledTime;

        Matrix4x4 previous = GUI.matrix;
        float scale = Screen.height / ReferenceHeight;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        Color antes = GUI.color;
        DrawDefeat(ReferenceHeight * ((float)Screen.width / Screen.height));
        GUI.color = antes;
        GUI.matrix = previous;
    }

    private void DrawDefeat(float refWidth)
    {
        float t = Time.unscaledTime - _desde;
        EstiloHud.Relleno(new Rect(0f, 0f, refWidth, ReferenceHeight), new Color(0.015f, 0.018f, 0.025f, 0.8f * Mathf.Clamp01(t / 0.8f)));
        EstiloHud.Relleno(new Rect(0f, 0f, refWidth, ReferenceHeight), new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.8f)), EstiloMenu.Vineta);

        // Con resultados, el panel crece para que quepa la tabla entre el titulo y los botones
        float tabla = ResumenPartida.Hay ? ResumenPartida.Alto + 16f : 0f;
        float w = 760f, h = 320f + tabla;
        float x = (refWidth - w) / 2f, y = (ReferenceHeight - h) / 2f + (1f - EstiloMenu.Frenada(t / 0.6f)) * 24f;

        // Se puede perder por caer todos o porque la bomba explota con el equipo dentro
        bool porBomba = MisionBomba.Instance != null && MisionBomba.Instance.Fase == FaseBomba.Explotada;

        EstiloHud.Etiqueta(new Rect(x, y, w, 80f), porBomba ? "LA BOMBA HA EXPLOTADO" : "HABÉIS CAÍDO",
                           EstiloHud.Gui(porBomba ? 56 : 68, TextAnchor.MiddleCenter), EstiloHud.Rojo);
        EstiloHud.Etiqueta(new Rect(x, y + 86f, w, 34f), porBomba ? "No habéis llegado a la salida a tiempo" : "No quedan vidas de equipo",
                           EstiloHud.Gui(21, TextAnchor.MiddleCenter, false), EstiloHud.Suave);

        if (ResumenPartida.Hay)
            ResumenPartida.Dibujar(new Rect(x + 20f, y + 150f, w - 40f, ResumenPartida.Alto));

        if (EstiloHud.BotonGui(new Rect(x + 160f, y + 170f + tabla, w - 320f, 54f), ConBoton("REINICIAR PARTIDA", BotonMando.Sur), true))
            MatchManager.Instance.RestartMatchServerRpc();

        if (EstiloHud.BotonGui(new Rect(x + 160f, y + 236f + tabla, w - 320f, 54f), ConBoton("VOLVER AL MENÚ", BotonMando.Este), false))
            VolverAlMenu();
    }
}
