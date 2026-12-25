using System;
using System.Collections.Generic;
using UnityEngine;

public enum EstadoTwitch : byte { Apagado, Conectando, Conectado, CanalNoExiste, SinConexion }

public struct MensajeTwitch
{
    public string login;     // el nombre de la cuenta, en minusculas: identifica a la persona
    public string nombre;    // como se ensena
    public string texto;
    public bool manda;       // es el dueno del canal o un moderador
}

// Lee el chat de un canal de Twitch. SOLO LEE: no escribe, no necesita cuenta, clave ni
// permiso de nadie (entra como invitado anonimo "justinfan", igual que quien mira un
// directo sin registrarse). Por eso basta con el nombre del canal.
//
// Aqui no se decide nada del juego: avisa de cada mensaje con 'Llega' y de cada persona
// expulsada con 'Expulsado'. Quien los usa es ModoTwitch. Si se corta, vuelve a entrar solo.
//
// Si Twitch cerrara algun dia la entrada anonima, la via oficial es EventSub
// (channel.chat.message), que exige que el dueno del canal inicie sesion.
public class ChatTwitch : MonoBehaviour
{
    /// <summary>Solo la cambia la prueba con un servidor de mentira.</summary>
    public static string Direccion = "wss://irc-ws.chat.twitch.tv:443";

    public static event Action<MensajeTwitch> Llega;
    public static event Action<string> Expulsado;

    public static EstadoTwitch Estado { get; private set; }
    /// <summary>Canal al que se quiere estar conectado; vacio = ninguno.</summary>
    public static string Canal { get; private set; } = "";
    /// <summary>Mensajes leidos desde que se conecto.</summary>
    public static int Mensajes { get; private set; }
    /// <summary>Para las pruebas: se da por conectado sin salir a internet (ver Simular).</summary>
    public static bool Simulado;

    private static ChatTwitch _yo;
    private CableTwitch _cable;
    private bool _presentado, _dentro;
    private float _desde, _ultimoDato, _reintento;
    private int _fallos;

    // Cuentas que hablan solas en muchos canales
    private static readonly HashSet<string> Bots = new HashSet<string>
    {
        "nightbot", "streamelements", "streamlabs", "moobot", "fossabot", "wizebot", "sery_bot", "soundalerts",
        "botrixoficial", "kofistreambot", "pokemoncommunitygame", "tangiabot", "blerp", "streamstickers"
    };

    // ---------- Uso ----------

    /// <summary>Deja solo el nombre: vale pegar la direccion entera del canal. Vacio si no puede ser un canal.</summary>
    public static string Limpiar(string escrito)
    {
        string s = (escrito ?? "").Trim().ToLowerInvariant();
        int i = s.IndexOf("twitch.tv/", StringComparison.Ordinal);
        if (i >= 0) s = s.Substring(i + 10);
        s = s.TrimStart('@', '#', '/');
        int fin = s.IndexOfAny(new[] { '/', '?', ' ', '#' });
        if (fin >= 0) s = s.Substring(0, fin);
        if (s.Length < 2 || s.Length > 25) return "";
        foreach (char c in s) if (!EsDeNombre(c)) return "";
        return s;
    }

    private static bool EsDeNombre(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';

    /// <summary>Entrar en un canal. Se puede llamar cada fotograma: si ya es ese, no hace nada.</summary>
    public static void Conectar(string canal)
    {
        canal = Limpiar(canal);
        if (canal.Length == 0) { Desconectar(); return; }
        if (canal == Canal) return;
        if (_yo == null)
        {
            var go = new GameObject("ChatTwitch");
            DontDestroyOnLoad(go);
            _yo = go.AddComponent<ChatTwitch>();
        }
        Canal = canal;
        Mensajes = 0;
        _yo._fallos = 0;
        _yo.Abrir();
    }

    public static void Desconectar()
    {
        if (Canal.Length == 0) return;
        Canal = "";
        Estado = EstadoTwitch.Apagado;
        if (_yo != null) _yo.Soltar();
    }

    /// <summary>Como si alguien lo hubiera escrito en el chat (pruebas).</summary>
    public static void Simular(string quien, string texto, bool manda = false) =>
        Entregar(new MensajeTwitch { login = quien.ToLowerInvariant(), nombre = quien, texto = texto, manda = manda });

    private static void Entregar(MensajeTwitch m)
    {
        if (m.login.Length == 0) return;
        Mensajes++;
        if (Bots.Contains(m.login)) return;
        Llega?.Invoke(m);
    }

    // ---------- Conexion ----------

    private void Abrir()
    {
        Soltar();
        Estado = EstadoTwitch.Conectando;
        _desde = _ultimoDato = Time.unscaledTime;
        if (Simulado) { Estado = EstadoTwitch.Conectado; return; }
        _cable = new CableTwitch(Direccion);
    }

    private void Soltar()
    {
        if (_cable != null) _cable.Cerrar();
        _cable = null;
        _presentado = _dentro = false;
    }

    void OnDestroy() => Soltar();

    void Update()
    {
        if (Canal.Length == 0 || Simulado) return;
        float ahora = Time.unscaledTime;

        if (_cable == null)
        {
            if (ahora >= _reintento) Abrir();
            return;
        }

        if (!_presentado && _cable.Estado == CableTwitch.Fase.Abierto)
        {
            _presentado = true;
            _desde = ahora;
            // Cada orden en su propio mensaje: si van juntas, Twitch solo atiende la primera
            _cable.Enviar("CAP REQ :twitch.tv/tags twitch.tv/commands");
            _cable.Enviar("NICK justinfan" + UnityEngine.Random.Range(10000, 99999));
            _cable.Enviar("JOIN #" + Canal);
        }

        // Con un tope por fotograma, por si llega de golpe una avalancha
        for (int i = 0; i < 200 && _cable != null && _cable.Leer(out string texto); i++)
        {
            _ultimoDato = ahora;
            foreach (string linea in texto.Split('\n')) if (linea.Length > 1) Leer(linea.TrimEnd('\r'));
        }
        if (_cable == null) return;

        if (_cable.Estado == CableTwitch.Fase.Cerrado) Cortado(_cable.Error);
        // Twitch saluda cada cinco minutos aunque nadie hable
        else if (ahora - _ultimoDato > 400f) Cortado("sin noticias");
        // Un canal que no existe no da error: simplemente no contesta
        else if (_presentado && !_dentro && Estado == EstadoTwitch.Conectando && ahora - _desde > 8f) Estado = EstadoTwitch.CanalNoExiste;
    }

    private void Cortado(string motivo)
    {
        Soltar();
        Estado = EstadoTwitch.SinConexion;
        _reintento = Time.unscaledTime + Mathf.Min(30f, 2f * Mathf.Pow(2f, _fallos++));
        Debug.LogWarning("[Twitch] Conexion cortada (" + motivo + "): se reintenta solo");
    }

    // ---------- Lo que llega ----------
    // @tags :quien!quien@quien.tmi.twitch.tv PRIVMSG #canal :texto

    private void Leer(string linea)
    {
        string tags = "", quien = "";
        int p = 0;
        if (linea[0] == '@')
        {
            p = linea.IndexOf(' ');
            if (p < 0) return;
            tags = linea.Substring(1, p - 1);
            p++;
        }
        if (p < linea.Length && linea[p] == ':')
        {
            int f = linea.IndexOf(' ', p);
            if (f < 0) return;
            quien = linea.Substring(p + 1, f - p - 1);
            int ex = quien.IndexOf('!');
            if (ex > 0) quien = quien.Substring(0, ex);
            p = f + 1;
        }
        int finOrden = linea.IndexOf(' ', p);
        string orden = finOrden < 0 ? linea.Substring(p) : linea.Substring(p, finOrden - p);
        int dos = finOrden < 0 ? -1 : linea.IndexOf(" :", finOrden, StringComparison.Ordinal);
        string resto = dos < 0 ? "" : linea.Substring(dos + 2);

        switch (orden)
        {
            case "PRIVMSG":
                // "/me dice" llega envuelto en \u0001ACTION ...\u0001
                if (resto.StartsWith("\u0001ACTION ", StringComparison.Ordinal)) resto = resto.Substring(8).TrimEnd('\u0001');
                string insignias = Tag(tags, "badges");
                Entregar(new MensajeTwitch
                {
                    login = quien.ToLowerInvariant(),
                    nombre = Visible(Tag(tags, "display-name"), quien),
                    texto = resto,
                    manda = Tag(tags, "mod") == "1" || insignias.Contains("broadcaster/")
                });
                break;
            case "PING":
                _cable?.Enviar("PONG :" + resto);
                break;
            case "ROOMSTATE":
                _dentro = true;
                _fallos = 0;
                Estado = EstadoTwitch.Conectado;
                break;
            case "NOTICE":
                if (Tag(tags, "msg-id") == "msg_channel_suspended") Estado = EstadoTwitch.CanalNoExiste;
                break;
            case "CLEARCHAT":   // sin nombre es "vaciar el chat": no es contra nadie
                if (resto.Length > 0) Expulsado?.Invoke(resto.ToLowerInvariant());
                break;
            case "RECONNECT":
                Cortado("Twitch pide volver a entrar");
                _reintento = Time.unscaledTime + 1f;
                break;
        }
    }

    // El nombre elegido puede ir en japones o ruso, y la letra del juego no lo tiene
    private static string Visible(string elegido, string login)
    {
        if (elegido.Length == 0 || elegido.Length > 25) return login;
        foreach (char c in elegido) if (!EsDeNombre(c)) return login;
        return elegido;
    }

    private static string Tag(string tags, string clave)
    {
        int i = 0;
        while (i < tags.Length)
        {
            int fin = tags.IndexOf(';', i);
            if (fin < 0) fin = tags.Length;
            if (fin - i > clave.Length && tags[i + clave.Length] == '=' && string.CompareOrdinal(tags, i, clave, 0, clave.Length) == 0)
                return tags.Substring(i + clave.Length + 1, fin - i - clave.Length - 1);
            i = fin + 1;
        }
        return "";
    }
}
