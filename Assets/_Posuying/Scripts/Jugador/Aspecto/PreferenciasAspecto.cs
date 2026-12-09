using System.Collections.Generic;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using UnityEngine;

// El aspecto que tiene elegido el jugador de ESTE equipo.
//
// Se guarda en el equipo (PlayerPrefs) y, con la sesion iniciada en una cuenta,
// tambien en Cloud Save: asi le sigue en PC, navegador y movil. Lo que se guarda
// son los ids del catalogo, no los indices (ver DatosAspecto).
public static class PreferenciasAspecto
{
    private const string Clave = "aspecto";                  // la misma en el equipo y en la cuenta
    private const string ClaveColorAntigua = "player_color"; // antes solo habia color: se respeta

    /// <summary>Ha llegado de la cuenta un aspecto distinto (elegido en otro dispositivo).</summary>
    public static event System.Action AlCambiar;

    [System.Serializable]
    private class Guardado
    {
        public string traje = "", color = "", cabeza = "", cara = "", espalda = "";
    }

    private static bool _leido;
    private static DatosAspecto _actual;
    private static string _cuentaTraida;      // PlayerId cuya copia ya se ha leido
    private static bool _subiendo, _pendiente;

    public static DatosAspecto Actual
    {
        get
        {
            if (!_leido) { _actual = LeerDelEquipo(); _leido = true; }
            return _actual;
        }
    }

    /// <summary>Lo elegido en la taquilla: al equipo ya y a la cuenta en cuanto se pueda.</summary>
    public static void Guardar(DatosAspecto d)
    {
        var catalogo = CatalogoAspecto.Instancia;
        d = d.Validado(catalogo);
        if (d.Equals(Actual)) return;

        _actual = d;
        PlayerPrefs.SetString(Clave, AJson(d, catalogo));
        PlayerPrefs.Save();
        SubirACuenta();
    }

    // ---------- Equipo ----------

    private static DatosAspecto LeerDelEquipo()
    {
        var catalogo = CatalogoAspecto.Instancia;
        string json = PlayerPrefs.GetString(Clave, "");
        if (!string.IsNullOrEmpty(json)) return DesdeJson(json, catalogo);

        // Version anterior: solo el color del uniforme, por su posicion en la lista
        var d = DatosAspecto.PorDefecto;
        d.color = PlayerPrefs.GetInt(ClaveColorAntigua, 0);
        return d.Validado(catalogo);
    }

    // ---------- Cuenta ----------

    /// <summary>Trae de la cuenta lo elegido en otro dispositivo. Una vez por cuenta: se puede llamar siempre.</summary>
    public static async void TraerDeCuenta()
    {
        if (!Cuenta.Conectada) return;
        string cuenta = AuthenticationService.Instance.PlayerId;
        if (string.IsNullOrEmpty(cuenta) || cuenta == _cuentaTraida) return;
        _cuentaTraida = cuenta;

        try
        {
            var datos = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { Clave });
            if (datos != null && datos.TryGetValue(Clave, out var item))
            {
                var catalogo = CatalogoAspecto.Instancia;
                var d = DesdeJson(item.Value.GetAs<string>(), catalogo);
                if (!d.Equals(Actual))
                {
                    _actual = d;
                    _leido = true;
                    PlayerPrefs.SetString(Clave, AJson(d, catalogo));
                    PlayerPrefs.Save();
                    AlCambiar?.Invoke();
                }
            }
            else SubirACuenta();   // cuenta sin aspecto todavia: se sube el de este equipo
        }
        catch (System.Exception e)
        {
            _cuentaTraida = null;   // se vuelve a intentar la proxima vez
            Debug.LogWarning("[Aspecto] No se pudo leer de la cuenta: " + e.Message);
        }
    }

    // Varios clics seguidos en la taquilla: mientras se sube uno, los demas se
    // juntan y al terminar se sube solo el ultimo. Sin temporizadores (en el
    // navegador Task.Delay no siempre vuelve).
    private static async void SubirACuenta()
    {
        if (!Cuenta.Conectada) return;
        if (_subiendo) { _pendiente = true; return; }

        _subiendo = true;
        try
        {
            do
            {
                _pendiente = false;
                string json = AJson(Actual, CatalogoAspecto.Instancia);
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { Clave, json } });
            }
            while (_pendiente && Cuenta.Conectada);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Aspecto] No se pudo guardar en la cuenta: " + e.Message);
        }
        finally
        {
            _subiendo = false;
        }
    }

    // ---------- Ids <-> indices ----------

    private static string AJson(DatosAspecto d, CatalogoAspecto catalogo)
    {
        var g = new Guardado();
        if (catalogo != null)
        {
            g.traje = catalogo.TrajeEn(d.traje)?.id ?? "";
            g.color = catalogo.ColorEn(d.color)?.id ?? "";
            g.cabeza = catalogo.AccesorioEn(d.cabeza)?.id ?? "";
            g.cara = catalogo.AccesorioEn(d.cara)?.id ?? "";
            g.espalda = catalogo.AccesorioEn(d.espalda)?.id ?? "";
        }
        return JsonUtility.ToJson(g);
    }

    private static DatosAspecto DesdeJson(string json, CatalogoAspecto catalogo)
    {
        var d = DatosAspecto.PorDefecto;
        if (catalogo == null || string.IsNullOrEmpty(json)) return d;

        Guardado g;
        try { g = JsonUtility.FromJson<Guardado>(json); }
        catch (System.Exception) { return d; }
        if (g == null) return d;

        d.traje = Mathf.Max(0, catalogo.IndiceTraje(g.traje));
        d.color = Mathf.Max(0, catalogo.IndiceColor(g.color));
        d.cabeza = catalogo.IndiceAccesorio(g.cabeza);
        d.cara = catalogo.IndiceAccesorio(g.cara);
        d.espalda = catalogo.IndiceAccesorio(g.espalda);
        return d.Validado(catalogo);
    }
}
