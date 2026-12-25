using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace Posuying.Launcher
{
    // version.json: que archivos tiene una version del juego y de donde se bajan. Lo escribe
    // el Publicador y lo lee el launcher; los dos usan esta misma clase.
    //
    // El juego va repartido en unos pocos paquetes .zip. De una version a otra solo cambian
    // algunos, y el resto se sigue bajando de la version en la que se subio por primera vez:
    // por eso no hay que borrar las versiones antiguas de GitHub.
    public class Manifiesto
    {
        /// <summary>Donde se publican las versiones.</summary>
        public const string Repositorio = "https://github.com/NKN505/Posuying";
        public const int FormatoActual = 1;

        public int formato = FormatoActual;
        public string id;              // cambia si cambia cualquier archivo
        public string version;
        public string fecha;
        public List<string> novedades = new List<string>();
        public List<Paquete> paquetes = new List<Paquete>();
        public ArchivoLauncher launcher;

        [IgnoreDataMember] public IEnumerable<Archivo> Archivos => paquetes.SelectMany(p => p.archivos);
        public long BytesInstalado => Archivos.Sum(a => a.bytes);
        public long BytesDescarga => paquetes.Sum(p => p.bytes);

        /// <summary>Null si se puede usar, o por que no.</summary>
        public string Error()
        {
            if (formato > FormatoActual) return "Esta versión del juego necesita un launcher más nuevo.";
            if (paquetes == null || paquetes.Count == 0 || string.IsNullOrEmpty(id)) return "La lista de archivos está vacía.";
            foreach (var p in paquetes)
            {
                if (!NombreDePaquete(p.archivo) || p.sha256 == null || p.sha256.Length != 64) return "Paquete no válido: " + p.nombre;
                foreach (var a in p.archivos)
                    if (!RutaSegura(a.ruta) || a.sha256 == null || a.sha256.Length != 64) return "Archivo no válido: " + a.ruta;
            }
            return null;
        }

        private static bool NombreDePaquete(string n) => !string.IsNullOrEmpty(n) && n.EndsWith(".zip") && n.IndexOfAny(new[] { '/', '\\', ':' }) < 0;

        /// <summary>Una ruta que no se sale de la carpeta del juego.</summary>
        public static bool RutaSegura(string r) =>
            !string.IsNullOrEmpty(r) && r.IndexOfAny(new[] { '\\', ':', '*', '?', '"', '<', '>', '|' }) < 0 && !r.StartsWith("/") &&
            !r.Split('/').Any(t => t == "" || t == "." || t == "..");

        // ---------- Reparto en paquetes ----------

        /// <summary>
        /// En que paquete va cada archivo. Juntos los que suelen cambiar a la vez: con solo
        /// codigo nuevo no hay que volver a bajar ni las texturas ni el sonido.
        /// </summary>
        public static string PaqueteDe(string ruta, long bytes)
        {
            string r = ruta.ToLowerInvariant();
            if (r.EndsWith(".ress") && bytes > 8 * 1024 * 1024) return r.Contains("sharedassets") ? "texturas" : "personajes";
            if (r.Contains("/streamingassets/audio/")) return "sonido";
            if (r.StartsWith("unityplayer.dll") || r.StartsWith("unitycrashhandler") || r.StartsWith("monobleedingedge/") || r.StartsWith("d3d12/")) return "motor";
            if (r.EndsWith(".assets") && bytes > 1024 * 1024) return "escenas";
            return "juego";
        }

        /// <summary>Huella de un conjunto de archivos: cambia si cambia el contenido o el nombre de alguno.</summary>
        public static string HuellaDe(IEnumerable<Archivo> archivos)
        {
            string todo = string.Concat(archivos.OrderBy(a => a.ruta, StringComparer.Ordinal).Select(a => a.ruta + "|" + a.sha256 + "\n"));
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(todo))).Substring(0, 16);
        }

        public static string Sha256(string ruta)
        {
            using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            using (var sha = new SHA256Cng()) return Hex(sha.ComputeHash(f));
        }

        public static string Hex(byte[] b)
        {
            var s = new StringBuilder(b.Length * 2);
            foreach (byte x in b) s.Append(x.ToString("x2"));
            return s.ToString();
        }
    }

    public class Paquete
    {
        public string nombre;          // texturas, sonido, juego...
        public string huella;          // la de sus archivos: si no cambia, no se vuelve a subir
        public string archivo;         // nombre del .zip en GitHub
        public string url;
        public long bytes;
        public string sha256;
        public List<Archivo> archivos = new List<Archivo>();
    }

    public class Archivo
    {
        public string ruta;            // dentro de la carpeta del juego, con /
        public long bytes;
        public string sha256;
    }

    public class ArchivoLauncher
    {
        public string version;
        public string url;
        public long bytes;
        public string sha256;
    }
}
