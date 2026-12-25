using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    /// <summary>Algo ha ido mal, ya explicado para el jugador.</summary>
    public class Fallo : Exception
    {
        /// <summary>El codigo de Unity (WRONG_USERNAME_PASSWORD, INVALID_SESSION_TOKEN...), si lo hay.</summary>
        public readonly string Codigo;
        /// <summary>No es un "no" del servidor: no se ha podido preguntar.</summary>
        public readonly bool SinConexion;

        public Fallo(string mensaje, string codigo = "", bool sinConexion = false) : base(mensaje)
        {
            Codigo = codigo ?? "";
            SinConexion = sinConexion;
        }
    }

    // Las peticiones a los servicios de Unity: los mismos que usa el juego por dentro.
    public static class Servicios
    {
        // Identificador publico del proyecto en Unity Cloud: va tambien dentro del juego
        public const string Proyecto = "3dd986d9-11b9-486a-9672-d0be5545c930";
        private const string UrlCuentas = "https://player-auth.services.api.unity.com/v1/authentication/";
        private const string UrlNube = "https://cloud-code.services.api.unity.com/v1/projects/" + Proyecto + "/scripts/";

        // La primera llamada del dia a Cloud Code tarda hasta 8 s
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        public class RespError { public string title; public string detail; }

        /// <summary>Servicio de cuentas.</summary>
        public static Task<string> Cuentas(string que, string cuerpo) => Pedir(UrlCuentas + que, cuerpo, null);

        /// <summary>Un script de Assets/_Posuying/CloudCode. Devuelve todo el JSON de la respuesta.</summary>
        public static Task<string> Nube(string script, string cuerpo, string acceso) => Pedir(UrlNube + script, cuerpo, acceso);

        private static async Task<string> Pedir(string url, string cuerpo, string acceso)
        {
            using (var p = new HttpRequestMessage(HttpMethod.Post, url))
            {
                p.Content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
                if (acceso != null) p.Headers.Authorization = new AuthenticationHeaderValue("Bearer", acceso);
                else
                {
                    p.Headers.Add("ProjectId", Proyecto);
                    p.Headers.Add("UnityEnvironment", "production");
                    p.Headers.Add("Error-Version", "v1");
                }

                int estado;
                string texto;
                var reloj = Stopwatch.StartNew();
                try
                {
                    using (var r = await Http.SendAsync(p).ConfigureAwait(false))
                    {
                        estado = (int)r.StatusCode;
                        texto = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is WebException)
                {
                    Registro.Apuntar("Sin respuesta de " + new Uri(url).Host + ": " + e.GetBaseException().Message);
                    throw new Fallo("Sin conexión con el servidor. Revisa tu internet.", "", true);
                }

                if (reloj.Elapsed.TotalSeconds > 4) Registro.Apuntar(new Uri(url).AbsolutePath + " ha tardado " + reloj.Elapsed.TotalSeconds.ToString("0.0") + " s");
                if (estado >= 200 && estado < 300) return texto;

                RespError error = null;
                try { error = Json.Leer<RespError>(texto); } catch (Exception) { }
                string codigo = error?.title ?? "";
                Registro.Apuntar("Respuesta " + estado + " de " + new Uri(url).AbsolutePath + ": " + codigo + " " + error?.detail);
                if (estado >= 500 || estado == 429)
                    throw new Fallo("El servidor está ocupado. Prueba en un momento.", codigo, true);
                throw new Fallo(error?.detail ?? "El servidor ha respondido " + estado + ".", codigo);
            }
        }
    }
}
