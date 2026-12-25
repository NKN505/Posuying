using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    // Prepara una build de Windows para subirla a GitHub: la reparte en paquetes .zip, escribe
    // version.json (la lista que lee el launcher) y lo deja todo en una carpeta. No sube nada.
    //
    // Los paquetes que no han cambiado desde la version anterior no se vuelven a hacer: siguen
    // bajandose de donde estan. Por eso no hay que borrar versiones antiguas de GitHub.
    //
    // Lo normal es usarlo desde Unity: Posuying > Launcher > Preparar version. A mano:
    //
    //   Publicador -juego <build> -launcher <PosuyingLauncher.exe> -version 0.3.0
    //              -novedades <texto.txt> -salida <carpeta>
    //
    //   -anterior <archivo o direccion>  version.json con el que comparar (si no, el publicado)
    //   -completa                        no compara: hace todos los paquetes
    //   -pruebas <direccion>             otra direccion en vez de GitHub, y admite builds de desarrollo
    public static class Publicador
    {
        // Lo que Unity deja al lado de la build y no es del juego
        private static readonly string[] Sobra = { "_BackUpThisFolder_ButDontShipItWithYourGame/", "_BurstDebugInformation_DoNotShip/" };

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try { Preparar(args).GetAwaiter().GetResult(); return 0; }
            catch (Aviso a) { Console.WriteLine("ERROR: " + a.Message); return 1; }
            catch (Exception e) { Console.WriteLine("ERROR: " + e); return 2; }
        }

        private class Aviso : Exception { public Aviso(string m) : base(m) { } }

        private static async Task Preparar(string[] args)
        {
            string Dato(string nombre, bool obligatorio = true)
            {
                int i = Array.IndexOf(args, nombre);
                if (i >= 0 && i + 1 < args.Length) return args[i + 1];
                if (obligatorio) throw new Aviso("Falta " + nombre);
                return null;
            }

            string juego = Path.GetFullPath(Dato("-juego")), launcher = Dato("-launcher"), version = Dato("-version"), salida = Path.GetFullPath(Dato("-salida"));
            string pruebas = Dato("-pruebas", false);
            string origen = pruebas ?? Manifiesto.Repositorio;

            if (!Regex.IsMatch(version, @"^\d+\.\d+(\.\d+)?$")) throw new Aviso("La versión tiene que ser como 0.3.0, y no \"" + version + "\".");
            if (!File.Exists(Path.Combine(juego, "Posuying.exe"))) throw new Aviso("En " + juego + " no hay una build del juego.");
            if (!File.Exists(launcher)) throw new Aviso("No está el launcher: " + launcher);
            // Una build de desarrollo no pide cuenta ni licencia: no puede llegar a los jugadores
            if (pruebas == null && File.ReadAllText(Path.Combine(juego, "Posuying_Data", "boot.config")).Contains("player-connection-mode"))
                throw new Aviso("Es una build de desarrollo. Para publicar hay que hacerla sin «Development Build».");
            if (Directory.Exists(salida) && Directory.EnumerateFileSystemEntries(salida).Any()) throw new Aviso("La carpeta " + salida + " no está vacía.");
            Directory.CreateDirectory(salida);

            Manifiesto antes = args.Contains("-completa") ? null : await LeerAnterior(Dato("-anterior", false) ?? origen + "/releases/latest/download/version.json");
            if (antes != null && new Version(version) <= new Version(antes.version))
                throw new Aviso("La última publicada es la " + antes.version + ": esta tiene que llevar un número más alto.");

            Console.WriteLine("Leyendo la build...");
            var archivos = Listar(juego);
            var m = new Manifiesto { version = version, fecha = DateTime.Now.ToString("yyyy-MM-dd"), novedades = LeerNovedades(Dato("-novedades", false)), id = Manifiesto.HuellaDe(archivos) };

            var nuevos = new List<Paquete>();
            foreach (var g in archivos.GroupBy(a => Manifiesto.PaqueteDe(a.ruta, a.bytes)).OrderBy(g => g.Key))
            {
                var lista = g.OrderBy(a => a.ruta, StringComparer.Ordinal).ToList();
                string huella = Manifiesto.HuellaDe(lista);
                var igual = antes?.paquetes.FirstOrDefault(p => p.huella == huella);
                if (igual != null) { m.paquetes.Add(igual); Console.WriteLine("  = " + igual.nombre + ": sin cambios"); continue; }
                var nuevo = new Paquete { nombre = g.Key, huella = huella, archivo = g.Key + "-" + huella + ".zip", archivos = lista };
                nuevo.url = origen + "/releases/download/v" + version + "/" + nuevo.archivo;
                m.paquetes.Add(nuevo);
                nuevos.Add(nuevo);
            }

            Parallel.ForEach(nuevos, new ParallelOptions { MaxDegreeOfParallelism = 3 }, p =>
            {
                string zip = Path.Combine(salida, p.archivo);
                Comprimir(juego, p.archivos, zip);
                p.bytes = new FileInfo(zip).Length;
                p.sha256 = Manifiesto.Sha256(zip);
                Console.WriteLine("  + " + p.nombre + ": " + Megas(p.bytes));
            });

            string exe = Path.Combine(salida, "PosuyingLauncher.exe");
            File.Copy(launcher, exe);
            m.launcher = new ArchivoLauncher
            {
                version = FileVersionInfo.GetVersionInfo(exe).FileVersion, bytes = new FileInfo(exe).Length, sha256 = Manifiesto.Sha256(exe),
                url = origen + "/releases/download/v" + version + "/PosuyingLauncher.exe"
            };
            if (antes?.launcher != null && antes.launcher.version == m.launcher.version && antes.launcher.sha256 != m.launcher.sha256)
                Console.WriteLine("AVISO: el launcher ha cambiado, pero sigue siendo la versión " + m.launcher.version + ". Quien ya lo tiene no recibirá el nuevo: sube <Version> en PosuyingLauncher.csproj.");

            string error = m.Error();
            if (error != null) throw new Aviso(error);
            File.WriteAllText(Path.Combine(salida, "version.json"), Json.Escribir(m, true));

            Console.WriteLine("Versión " + version + ": " + archivos.Count + " archivos, " + Megas(m.BytesInstalado) + ". Instalarla desde cero baja " + Megas(m.BytesDescarga) +
                              (antes != null ? "; actualizar desde la " + antes.version + ", " + Megas(nuevos.Sum(p => p.bytes)) : "") + ".");
            Console.WriteLine("LISTO: " + salida);
        }

        private static async Task<Manifiesto> LeerAnterior(string de)
        {
            if (!de.StartsWith("http")) return File.Exists(de) ? Json.LeerArchivo<Manifiesto>(de) ?? throw new Aviso("No se entiende " + de) : throw new Aviso("No está " + de);
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("PosuyingPublicador/1.0");
                try
                {
                    using (var r = await http.GetAsync(de))
                    {
                        if (r.StatusCode == HttpStatusCode.NotFound) { Console.WriteLine("Es la primera versión que se publica."); return null; }
                        r.EnsureSuccessStatusCode();
                        var m = Json.Leer<Manifiesto>(await r.Content.ReadAsStringAsync());
                        Console.WriteLine("La publicada ahora es la " + m.version + ".");
                        return m;
                    }
                }
                catch (Exception e) when (!(e is Aviso)) { throw new Aviso("No se ha podido leer la versión publicada (" + e.GetBaseException().Message + "). Mira la conexión y repite."); }
            }
        }

        // Una novedad por linea. Se admiten los guiones de una lista
        private static List<string> LeerNovedades(string archivo) =>
            archivo == null || !File.Exists(archivo) ? new List<string>()
            : File.ReadAllLines(archivo).Select(l => l.Trim().TrimStart('-', '*', '•').Trim()).Where(l => l != "").ToList();

        private static List<Archivo> Listar(string juego)
        {
            var rutas = Directory.GetFiles(juego, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(juego.Length).TrimStart('\\', '/').Replace('\\', '/'))
                .Where(r => !Sobra.Any(r.Contains)).ToList();
            foreach (string r in rutas) if (!Manifiesto.RutaSegura(r)) throw new Aviso("Un nombre de archivo que no vale: " + r);
            var lista = new Archivo[rutas.Count];
            Parallel.For(0, rutas.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                string f = Path.Combine(juego, rutas[i]);
                lista[i] = new Archivo { ruta = rutas[i], bytes = new FileInfo(f).Length, sha256 = Manifiesto.Sha256(f) };
            });
            return lista.OrderBy(a => a.ruta, StringComparer.Ordinal).ToList();
        }

        private static void Comprimir(string juego, List<Archivo> archivos, string zip)
        {
            using (var f = new FileStream(zip, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 20))
            using (var z = new ZipArchive(f, ZipArchiveMode.Create))
                foreach (var a in archivos)
                {
                    var e = z.CreateEntry(a.ruta, CompressionLevel.Optimal);
                    e.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);   // siempre igual: mismo contenido, mismo .zip
                    using (var de = new FileStream(Path.Combine(juego, a.ruta), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                    using (var hacia = e.Open()) de.CopyTo(hacia, 1 << 20);
                }
        }

        private static string Megas(long b) => b >= 10 << 20 ? (b >> 20) + " MB" : (b / 1048576.0).ToString("0.0") + " MB";
    }
}
