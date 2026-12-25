using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    // La licencia de la cuenta. Quien decide es el servidor (Assets/_Posuying/CloudCode).
    //
    // El launcher solo la ensena y deja canjear codigos: NO impide jugar sin ella. El juego
    // sera gratis hasta cierto punto, y que incluye cada version lo deciden el juego y el servidor.
    //
    // OJO: no preguntar con el juego abierto. Comprobar puede cambiar el ticket de la cuenta, y
    // al juego se le quedaria uno que ya no vale.
    public static class Licencia
    {
        public class RespComprobar { public bool tiene; public bool esAdmin; }
        public class RespCanjear { public bool ok; public string mensaje; }
        public class RespCrear { public bool ok; public string mensaje; public List<string> codigos; }
        public class Salida<T> { public T output; }
        public class SinDatos { }
        public class DatosCodigo { public string codigo; }
        public class DatosCrear { public int cantidad; public string nota; }
        public class Entrada<T> { public T @params; }

        public static bool Comprobada { get; private set; }
        public static bool Tiene { get; private set; }
        /// <summary>Puede crear codigos (lista ADMINS de los scripts del servidor).</summary>
        public static bool EsAdmin { get; private set; }

        private static async Task<R> Llamar<P, R>(string script, P datos)
        {
            string acceso = await Cuenta.Acceso();
            string r = await Servicios.Nube(script, Json.Escribir(new Entrada<P> { @params = datos }), acceso);
            return Json.Leer<Salida<R>>(r).output;
        }

        public static async Task Comprobar()
        {
            var r = await Llamar<SinDatos, RespComprobar>("ComprobarLicencia", new SinDatos());
            Tiene = r.tiene;
            EsAdmin = r.esAdmin;
            Comprobada = true;
        }

        public static async Task<(bool ok, string mensaje)> Canjear(string codigo)
        {
            // Vale pegarlo con espacios, en minusculas o junto a otros (se coge el primero)
            var m = Regex.Match((codigo ?? "").ToUpperInvariant(), "PSY-[A-Z0-9]{4}-[A-Z0-9]{4}");
            if (!m.Success) return (false, "Escribe un código con el formato PSY-XXXX-XXXX.");
            try
            {
                var r = await Llamar<DatosCodigo, RespCanjear>("CanjearCodigo", new DatosCodigo { codigo = m.Value });
                if (r.ok) await Comprobar();
                return (r.ok, r.mensaje);
            }
            catch (Fallo f) { return (false, f.SinConexion ? f.Message : "No se pudo canjear. Prueba en un momento."); }
        }

        public static async Task<(List<string> codigos, string mensaje)> CrearCodigos(int cantidad)
        {
            try
            {
                var r = await Llamar<DatosCrear, RespCrear>("CrearCodigos", new DatosCrear { cantidad = cantidad, nota = "Creados desde el launcher" });
                return (r.codigos ?? new List<string>(), r.mensaje ?? "");
            }
            catch (Fallo f) { return (new List<string>(), f.SinConexion ? f.Message : "No se pudieron crear."); }
        }

        /// <summary>Al cambiar de cuenta: lo de la anterior ya no vale.</summary>
        public static void Olvidar() => Comprobada = Tiene = EsAdmin = false;
    }
}
