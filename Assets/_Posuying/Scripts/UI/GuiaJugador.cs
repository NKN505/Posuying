using UnityEngine;

// Ayuda para quien juega por primera vez: nadie le habia dicho que tecla hace que.
//
//   - Al empezar cada partida van saliendo, de uno en uno, los controles
//     principales (se puede quitar en Opciones > Controles).
//   - Manteniendo H se ve la lista completa en cualquier momento (F1 en el
//     navegador abre la ayuda de Chrome/Brave).
//
// Lee las teclas de GameSettings, asi que si el jugador las cambia la ayuda lo
// refleja. Se crea sola al arrancar el juego; no hay que ponerla en la escena.
public class GuiaJugador : MonoBehaviour
{
    // Fija en el codigo: la escena aun guarda la F1 de antes
    [System.NonSerialized] public KeyCode teclaAyuda = KeyCode.H;
    [System.NonSerialized] public bool listaFija;      // para verla en las pruebas sin teclado
    [Tooltip("Segundos que se queda cada consejo al empezar la partida")]
    public float segundosPorConsejo = 5f;

    private bool _enJuegoAntes;
    private float _empezo = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CrearAlArrancar()
    {
        if (FindFirstObjectByType<GuiaJugador>() != null) return;
        var go = new GameObject("GuiaJugador");
        DontDestroyOnLoad(go);
        go.AddComponent<GuiaJugador>();
    }

    // El nombre del control en lo que el jugador este usando: tecla o boton del mando
    private static string N(Accion a) => Controles.Nombre(a);

    // Cada consejo alterna rotulo y tecla: "Correr", "Shift", "Saltar", "Espacio"...
    // Con un solo elemento es una frase suelta (en movil se explica el gesto, no la tecla).
    private static string[][] Consejos()
    {
        if (ControlesTactiles.Activos)
            return new[]
            {
                new[] { "Pon un dedo en la <b>mitad izquierda</b> para andar; empuja hasta el borde para <b>correr</b>" },
                new[] { "Arrastra en la <b>mitad derecha</b> para mirar. Si arrastras <b>FUEGO</b> disparas mientras giras" },
                new[] { "<b>GOLPE</b> no gasta balas; en un hueco vacío llevas el machete en la mano.  <b>LUZ</b> enciende la linterna.  <b>USAR PUERTA</b> abre y levanta compañeros" },
                new[] { "Arriba: inventario, marcar algo para el equipo, hablar (mantener) y chat.  Pausa: las tres rayas" },
            };

        bool mando = Controles.UsandoMando;
        return new[]
        {
            new[] { "Moverte", mando ? "Stick izquierdo" : "W A S D", "Correr", N(Accion.Correr),
                    "Agacharte", N(Accion.Agacharse), "Saltar", N(Accion.Saltar) },
            new[] { "Disparar", N(Accion.Disparar), "Apuntar", N(Accion.Apuntar), "Recargar", N(Accion.Recargar) },
            new[] { "Machete (no gasta balas)", N(Accion.Golpe) + " o un hueco vacío", "Linterna", N(Accion.Linterna) },
            new[] { "Inventario", N(Accion.Inventario), "Usar objeto", N(Accion.Usar), "Soltarlo", N(Accion.Soltar) },
            !Plataforma.HayChatDeVoz
                  ? (mando ? new[] { "Marcar para el equipo", N(Accion.Marcar) }
                           : new[] { "Marcar para el equipo", N(Accion.Marcar), "Chat", N(Accion.Chat) }) :
            mando ? new[] { "Marcar para el equipo", N(Accion.Marcar), "Hablar (mantener)", N(Accion.Voz) }
                  : new[] { "Marcar para el equipo", N(Accion.Marcar), "Hablar (mantener)", N(Accion.Voz), "Chat", N(Accion.Chat) },
            mando ? new[] { "Levantar a un compañero (mantener)", N(Accion.Interactuar) }
                  : new[] { "Levantar a un compañero (mantener)", N(Accion.Interactuar), "Ver todos los controles", "H" },
        };
    }

    private static string[,] Lista()
    {
        bool mando = Controles.UsandoMando;
        int n = Controles.Cuantas;
        var lista = new string[n + 3, 2];
        lista[0, 0] = "Moverse"; lista[0, 1] = mando ? "Stick izquierdo" : "W A S D";
        lista[1, 0] = "Mirar"; lista[1, 1] = mando ? "Stick derecho" : "Ratón";
        for (int i = 0; i < n; i++)
        {
            lista[i + 2, 0] = Controles.Etiqueta((Accion)i);
            lista[i + 2, 1] = N((Accion)i);
        }
        lista[n + 2, 0] = "Menú de pausa"; lista[n + 2, 1] = mando ? Controles.NombreBoton(BotonMando.Start) : "Escape";
        return lista;
    }

    void Update()
    {
        bool enJuego = NetworkPlayer.LocalPlayer != null && SalaEspera.EnJuego;
        if (enJuego && !_enJuegoAntes) _empezo = Time.unscaledTime;   // acaba de empezar la partida
        _enJuegoAntes = enJuego;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (NetworkPlayer.LocalPlayer == null || !SalaEspera.EnJuego) return;
        if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return;

        float escala = Screen.height / 1080f;
        Matrix4x4 antesM = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(escala, escala, 1f));
        float ancho = 1080f * ((float)Screen.width / Screen.height);

        if ((listaFija || Input.GetKey(teclaAyuda)) && !UIState.ChatOpen) DibujarLista(ancho);
        else if (GameSettings.ShowTips && !UIState.BlocksGameplay) DibujarConsejo(ancho);

        GUI.matrix = antesM;
    }

    private void DibujarConsejo(float ancho)
    {
        string[][] consejos = Consejos();
        float t = Time.unscaledTime - _empezo;
        int indice = Mathf.FloorToInt(t / segundosPorConsejo);
        if (t < 0f || indice >= consejos.Length) return;

        // Entra y sale con un fundido corto
        float dentro = t - indice * segundosPorConsejo;
        float alfa = Mathf.Clamp01(dentro / 0.4f) * Mathf.Clamp01((segundosPorConsejo - dentro) / 0.4f);

        const float y = 1080f - 250f, alto = 50f;
        string[] c = consejos[indice];
        if (c.Length == 1)
        {
            EstiloHud.FranjaGui(new Rect(ancho / 2f - 700f, y, 1400f, alto), alfa);
            EstiloHud.Etiqueta(new Rect(ancho / 2f - 600f, y, 1200f, alto), c[0],
                               EstiloHud.Gui(20, TextAnchor.MiddleCenter, false), EstiloHud.Alfa(EstiloHud.Texto, alfa));
            return;
        }

        var estilo = EstiloHud.Gui(19, TextAnchor.MiddleLeft);
        const float trasTecla = 10f, entrePares = 38f;
        float total = -entrePares;
        for (int i = 0; i + 1 < c.Length; i += 2)
            total += EstiloHud.AnchoTecla(c[i + 1], 17) + trasTecla + estilo.CalcSize(new GUIContent(c[i])).x + entrePares;

        EstiloHud.FranjaGui(new Rect((ancho - total) / 2f - 220f, y, total + 440f, alto), alfa);
        float x = (ancho - total) / 2f;
        for (int i = 0; i + 1 < c.Length; i += 2)
        {
            x += EstiloHud.TeclaGui(x, y + alto * 0.5f, c[i + 1], 17, alfa) + trasTecla;
            float w = estilo.CalcSize(new GUIContent(c[i])).x;
            EstiloHud.Etiqueta(new Rect(x, y, w, alto), c[i], estilo, EstiloHud.Alfa(EstiloHud.Suave, alfa));
            x += w + entrePares;
        }
    }

    private void DibujarLista(float ancho)
    {
        string[,] lista = Lista();
        int filas = lista.GetLength(0);
        const float alto = 36f;
        float w = 720f, h = 96f + filas * alto;
        Rect caja = new Rect((ancho - w) / 2f, (1080f - h) / 2f, w, h);
        EstiloHud.PanelGui(caja);
        EstiloHud.Etiqueta(new Rect(caja.x + 36f, caja.y + 18f, w, 44f), "CONTROLES", EstiloHud.Gui(32, TextAnchor.MiddleLeft), EstiloHud.Texto);
        for (int i = 0; i < filas; i++)
        {
            float y = caja.y + 76f + i * alto;
            if (i % 2 == 0) EstiloHud.Relleno(new Rect(caja.x + 20f, y, w - 40f, alto), new Color(0.09f, 0.095f, 0.11f, 0.7f));
            EstiloHud.Etiqueta(new Rect(caja.x + 36f, y, w * 0.6f, alto), lista[i, 0], EstiloHud.Gui(18, TextAnchor.MiddleLeft, false), EstiloHud.Texto);
            EstiloHud.TeclaGui(caja.xMax - 36f - EstiloHud.AnchoTecla(lista[i, 1], 16), y + alto * 0.5f, lista[i, 1], 16, 1f);
        }
    }
}
