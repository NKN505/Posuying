using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Los nuevos, al final: el numero viaja por la red
public enum EventoTwitch : byte
{
    Ninguno, Horda, Especial, Apagon, Niebla, Rapidos, Atasco,
    Botiquines, Municion, Cura, Claro, Lentos, Doble, Vida
}

public enum TonoTwitch { Suave, Normal, Cruel }

// Todo lo que puede hacer el chat, en una tabla: como se llama, con que orden se pide,
// si ayuda o fastidia y cuanto dura. Lo que hace cada uno esta en ModoTwitch.Aplicar.
//
// Para anadir uno: un valor en EventoTwitch, su fila aqui y su caso en ModoTwitch.Aplicar
// (y en ModoTwitch.SePuede, si no siempre tiene sentido).
public static class EventosTwitch
{
    public class Ficha
    {
        public EventoTwitch tipo;
        public string nombre;    // en la votacion y en la lista de efectos
        public string orden;     // lo que se escribe en el chat tras el "!"
        public string aviso;     // lo que leen los jugadores cuando pasa
        public bool bueno;       // ayuda a los jugadores
        public bool fuerte;      // de los que duelen: nunca en tono suave
        public float segundos;   // 0 = es algo del momento, no dura
    }

    public static readonly Ficha[] Todos =
    {
        Malo(EventoTwitch.Horda, "Una horda", "horda", "¡una horda!"),
        Malo(EventoTwitch.Especial, "Un enemigo especial", "especial", "un enemigo especial viene a por vosotros", true),
        Malo(EventoTwitch.Apagon, "Apagar las linternas", "apagon", "linternas apagadas", false, 20f),
        Malo(EventoTwitch.Niebla, "Niebla cerrada", "niebla", "la niebla se cierra", false, 45f),
        Malo(EventoTwitch.Rapidos, "Zombis rápidos", "rapidos", "los zombis corren más", false, 25f),
        Malo(EventoTwitch.Atasco, "Armas atascadas", "atasco", "armas atascadas: ¡al machete!", true, 15f),
        Bueno(EventoTwitch.Botiquines, "Botiquines", "botiquin", "un botiquín para cada uno"),
        Bueno(EventoTwitch.Municion, "Munición", "municion", "munición para todos"),
        Bueno(EventoTwitch.Cura, "Curaros", "cura", "os cura las heridas"),
        Bueno(EventoTwitch.Claro, "Noche clara", "claro", "la niebla se abre", 45f),
        Bueno(EventoTwitch.Lentos, "Zombis lentos", "lentos", "los zombis van más despacio", 25f),
        Bueno(EventoTwitch.Doble, "Doble daño", "doble", "hacéis el doble de daño", 20f),
        Bueno(EventoTwitch.Vida, "Una vida más", "vida", "una vida más para el equipo"),
    };

    private static Ficha Malo(EventoTwitch t, string nombre, string orden, string aviso, bool fuerte = false, float segundos = 0f) =>
        new Ficha { tipo = t, nombre = nombre, orden = orden, aviso = aviso, fuerte = fuerte, segundos = segundos };

    private static Ficha Bueno(EventoTwitch t, string nombre, string orden, string aviso, float segundos = 0f) =>
        new Ficha { tipo = t, nombre = nombre, orden = orden, aviso = aviso, bueno = true, segundos = segundos };

    public static Ficha De(EventoTwitch tipo)
    {
        foreach (var f in Todos) if (f.tipo == tipo) return f;
        return null;
    }

    public static Ficha DeOrden(string orden)
    {
        foreach (var f in Todos) if (f.orden == orden) return f;
        return null;
    }

    // ---------- Entender lo que se escribe ----------

    /// <summary>Voto: 1, 2 o 3; 0 si el mensaje no es un voto. Valen "1", "1!", "#2" o "3 3 3", pero no "1 hora".</summary>
    public static int Voto(string texto)
    {
        char voto = '\0';
        foreach (char c in texto)
        {
            if (c >= '1' && c <= '3' && (voto == '\0' || voto == c)) voto = c;
            else if (char.IsLetterOrDigit(c)) return 0;
        }
        return voto == '\0' ? 0 : voto - '0';
    }

    /// <summary>La orden ("!Apagón ya" -> "apagon"), sin mayusculas ni acentos; vacio si no lo es.</summary>
    public static string Orden(string texto)
    {
        texto = texto.TrimStart();
        if (texto.Length < 2 || texto[0] != '!') return "";
        int fin = texto.IndexOf(' ');
        string s = (fin < 0 ? texto.Substring(1) : texto.Substring(1, fin - 1)).ToLowerInvariant();
        if (s.Length > 20) return "";
        var limpio = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)) limpio.Append(c);
        s = limpio.ToString();
        if (s == "botiquines") return "botiquin";
        if (s == "balas") return "municion";
        if (s == "zombie") return "zombi";
        return s;
    }

    /// <summary>Un cartel para pegar en el chat, con lo que se puede hacer en esta partida.</summary>
    public static string Instrucciones(TonoTwitch tono, bool votos, bool nombres, bool ordenes)
    {
        var s = new StringBuilder("¡Juega con nosotros a Posuying!");
        if (votos) s.Append(" Cuando salga una votación, escribe 1, 2 o 3.");
        if (nombres) s.Append(" Escribe !zombi para salir como zombi.");
        if (ordenes) s.Append(" Órdenes: ").Append(ListaOrdenes(tono)).Append('.');
        return s.ToString();
    }

    public static string ListaOrdenes(TonoTwitch tono)
    {
        var lista = new List<string>();
        foreach (var f in Todos) if (Vale(f, tono)) lista.Add("!" + f.orden);
        return string.Join(" ", lista);
    }

    public static bool Vale(Ficha f, TonoTwitch tono) => tono != TonoTwitch.Suave || !f.fuerte;

    // ---------- Que se vota ----------

    /// <summary>Tres cosas distintas segun el tono, de las que ahora tienen sentido.</summary>
    public static List<EventoTwitch> Elegir(TonoTwitch tono, List<Ficha> posibles, EventoTwitch ultimo)
    {
        int buenos = tono == TonoTwitch.Suave ? 2 : tono == TonoTwitch.Normal ? (Random.value < 0.5f ? 1 : 2) : (Random.value < 0.35f ? 1 : 0);
        var bolsa = new List<Ficha>(posibles);
        if (bolsa.Count > 3) bolsa.RemoveAll(f => f.tipo == ultimo);
        for (int i = bolsa.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (bolsa[i], bolsa[k]) = (bolsa[k], bolsa[i]);
        }
        var salen = new List<EventoTwitch>();
        int faltanBuenos = buenos, faltanMalos = 3 - buenos;
        foreach (var f in bolsa)
        {
            if (f.bueno ? faltanBuenos <= 0 : faltanMalos <= 0) continue;
            if (f.bueno) faltanBuenos--; else faltanMalos--;
            salen.Add(f.tipo);
        }
        // Si no hay bastantes de un lado, se completa con lo que haya
        foreach (var f in bolsa) if (salen.Count < 3 && !salen.Contains(f.tipo)) salen.Add(f.tipo);
        for (int i = salen.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (salen[i], salen[k]) = (salen[k], salen[i]);
        }
        return salen;
    }
}
