using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    public enum Paso { Comprobando, Descargando, Instalando, Moviendo, Borrando }

    public struct Avance
    {
        public Paso paso;
        public long hecho, total;
        public double porSegundo;
    }

    // Descargar, comprobar y poner el juego en su carpeta.
    //
    // Nada se toca hasta que todo lo nuevo esta bajado y comprobado, asi que si se corta la
    // conexion o se cierra el launcher, el juego que habia sigue funcionando. Lo que ya se
    // hubiera bajado se aprovecha la proxima vez.
    //
    // Todo lo que tarda recibe "avance" (como va) y "parar" (el jugador se ha arrepentido).
    public static class Versiones
    {
        // Direccion fija de la ultima version. No se usa api.github.com: limita las consultas
        // por direccion de internet, y con una VPN o un movil se comparte con mucha gente.
        public static string Descargas = Manifiesto.Repositorio + "/releases/latest/download/";
        /// <summary>De donde pueden venir los paquetes. Otra direccion en version.json no se acepta.</summary>
        public static string OrigenValido = Manifiesto.Repositorio + "/releases/download/";

        private static readonly HttpClient Http = CrearCliente();

        private static HttpClient CrearCliente()
        {
            ServicePointManager.DefaultConnectionLimit = 8;
            var c = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.None }) { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("PosuyingLauncher/" + Rutas.Version.ToString(3));
            c.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
            return c;
        }

        // ---------- Que version hay ----------

        /// <summary>
        /// La ultima version publicada, o null si aun no hay ninguna. Sin validar: primero hay
        /// que mirar si trae un launcher nuevo, que igual es el que la entiende (ver Validar).
        /// </summary>
        public static async Task<Manifiesto> Consultar()
        {
            string texto;
            using (var tope = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                try
                {
                    using (var r = await Http.GetAsync(Descargas + "version.json", tope.Token).ConfigureAwait(false))
                    {
                        if (r.StatusCode == HttpStatusCode.NotFound) return null;
                        if (!r.IsSuccessStatusCode) throw new Fallo("No se ha podido mirar si hay versión nueva (GitHub responde " + (int)r.StatusCode + ").", "", true);
                        texto = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception e) when (EsDeRed(e)) { throw new Fallo("Sin conexión: no se ha podido mirar si hay versión nueva.", "", true); }
            }

            try { return Json.Leer<Manifiesto>(texto); }
            catch (Exception) { throw new Fallo("La información de la versión no se entiende."); }
        }

        /// <summary>Lanza un Fallo si esa version no se puede instalar.</summary>
        public static void Validar(Manifiesto m)
        {
            string error = m.Error();
            if (error == null && !m.paquetes.All(p => (p.url ?? "").StartsWith(OrigenValido))) error = "Un paquete viene de una dirección que no es la nuestra.";
            if (error != null) throw new Fallo(error);
        }

        private static bool EsDeRed(Exception e) =>
            e is HttpRequestException || e is WebException || e is OperationCanceledException || (e is IOException && !(e is FileNotFoundException));

        // ---------- Que hay instalado ----------

        public class ArchivoPuesto { public string ruta; public long bytes; public long fecha; public string sha256; }
        public class Instalado
        {
            public string id;
            public string version;
            public string launcher;   // quien lo ha instalado: el juego lo abre si alguien pulsa su .exe (ver Lanzador.cs en el juego)
            public List<ArchivoPuesto> archivos = new List<ArchivoPuesto>();
        }

        // Lo del launcher va dentro de la carpeta del juego, en una suya: si se mueve la carpeta
        // a mano o se cambia el disco de PC, lo sigue reconociendo
        private const string Nuestra = "_launcher";
        private static string Ficha(string juego) => Path.Combine(juego, Nuestra, "instalado.json");
        private static string Obra(string juego) => Path.Combine(juego, Nuestra, "descargas");

        public static Instalado LeerInstalado(string juego) => Json.LeerArchivo<Instalado>(Ficha(juego));
        /// <summary>En esa carpeta esta el juego, lo haya puesto el launcher o no.</summary>
        public static bool HayJuego(string juego) => File.Exists(Path.Combine(juego, "Posuying.exe")) && Directory.Exists(Path.Combine(juego, "Posuying_Data"));

        /// <summary>Esta el juego, pero no lo ha puesto un launcher: una copia que ya tenia el jugador.</summary>
        public static bool EsCopiaSuelta(string juego) => HayJuego(juego) && !Directory.Exists(Path.Combine(juego, Nuestra));

        /// <summary>La carpeta la puso otro launcher (otro Windows, otro PC): que el juego abra este.</summary>
        public static void Adoptar(string juego, Instalado i)
        {
            if (i.launcher == Instalacion.ExeLauncher) return;
            i.launcher = Instalacion.ExeLauncher;
            try { Json.EscribirArchivo(Ficha(juego), i); }
            catch (Exception e) { Registro.Apuntar("No se pudo apuntar el launcher en la carpeta: " + e.Message); }
        }

        private static string Local(string raiz, string ruta) => Path.Combine(raiz, ruta.Replace('/', Path.DirectorySeparatorChar));

        // Las huellas ya calculadas desde que se abrio el launcher: leer el juego entero cuesta
        private static readonly ConcurrentDictionary<string, ArchivoPuesto> Huellas = new ConcurrentDictionary<string, ArchivoPuesto>(StringComparer.OrdinalIgnoreCase);

        private static string Huella(FileInfo f, bool deNuevo)
        {
            if (!deNuevo && Huellas.TryGetValue(f.FullName, out var h) && h.bytes == f.Length && h.fecha == f.LastWriteTimeUtc.Ticks) return h.sha256;
            string sha = Manifiesto.Sha256(f.FullName);
            Huellas[f.FullName] = new ArchivoPuesto { bytes = f.Length, fecha = f.LastWriteTimeUtc.Ticks, sha256 = sha };
            return sha;
        }

        /// <summary>Lo que falta para tener una version.</summary>
        public class Plan
        {
            public List<Archivo> archivos;    // los que hay que poner
            public HashSet<string> bajados;   // de esos, los que ya se bajaron otra vez y esperan en "nuevo"
            public List<Paquete> paquetes;    // los que hay que bajar
            public long bytes;                // lo que queda por bajar
        }

        /// <summary>Compara la carpeta con una version. "aFondo" no se fia de las fechas: lee todos los archivos.</summary>
        public static Task<Plan> Faltan(Manifiesto m, string juego, bool aFondo, IProgress<Avance> avance, CancellationToken parar) =>
            Task.Run(() => FaltanAhora(m, juego, aFondo, avance, parar));

        private static Plan FaltanAhora(Manifiesto m, string juego, bool aFondo, IProgress<Avance> avance, CancellationToken parar)
        {
            var puestos = (LeerInstalado(juego)?.archivos ?? new List<ArchivoPuesto>()).ToDictionary(a => a.ruta);
            var todos = m.Archivos.ToList();
            var plan = new Plan { archivos = new List<Archivo>(), bajados = new HashSet<string>() };
            long total = todos.Sum(a => a.bytes), hecho = 0;
            var reloj = Stopwatch.StartNew();
            foreach (var a in todos)
            {
                parar.ThrowIfCancellationRequested();
                var f = new FileInfo(Local(juego, a.ruta));
                bool bien = f.Exists && f.Length == a.bytes;
                if (bien)
                    bien = !aFondo && puestos.TryGetValue(a.ruta, out var p) && p.fecha == f.LastWriteTimeUtc.Ticks && p.bytes == f.Length
                        ? p.sha256 == a.sha256
                        : Huella(f, aFondo) == a.sha256;
                if (!bien)
                {
                    plan.archivos.Add(a);
                    var n = new FileInfo(Local(Path.Combine(Obra(juego), "nuevo"), a.ruta));
                    if (n.Exists && n.Length == a.bytes && Huella(n, false) == a.sha256) plan.bajados.Add(a.ruta);
                }
                hecho += a.bytes;
                if (reloj.ElapsedMilliseconds > 100) { reloj.Restart(); avance?.Report(new Avance { paso = Paso.Comprobando, hecho = hecho, total = total }); }
            }
            var hacenFalta = new HashSet<string>(plan.archivos.Select(a => a.ruta).Where(r => !plan.bajados.Contains(r)));
            plan.paquetes = m.paquetes.Where(p => p.archivos.Any(a => hacenFalta.Contains(a.ruta))).ToList();
            plan.bytes = plan.paquetes.Sum(p => p.bytes - Bajado(p, juego));
            return plan;
        }

        // De un paquete, lo que ya hay descargado de otra vez
        private static string Parte(Paquete p, string juego) => Path.Combine(Obra(juego), p.sha256 + ".parte");
        private static long Bajado(Paquete p, string juego)
        {
            var f = new FileInfo(Parte(p, juego));
            return f.Exists && f.Length <= p.bytes ? f.Length : 0;
        }

        // ---------- Instalar, actualizar y reparar: es lo mismo ----------

        /// <summary>Devuelve cuantos archivos ha tenido que poner.</summary>
        public static Task<int> Poner(Manifiesto m, string juego, bool aFondo, IProgress<Avance> avance, CancellationToken parar) =>
            Task.Run(() => PonerAhora(m, juego, aFondo, avance, parar));

        private static async Task<int> PonerAhora(Manifiesto m, string juego, bool aFondo, IProgress<Avance> avance, CancellationToken parar)
        {
            try
            {
                string obra = Obra(juego), nuevo = Path.Combine(obra, "nuevo");
                Directory.CreateDirectory(obra);

                var plan = FaltanAhora(m, juego, aFondo, avance, parar);
                var rutas = new HashSet<string>(plan.archivos.Select(a => a.ruta).Where(r => !plan.bajados.Contains(r)));
                Registro.Apuntar("Version " + m.version + ": " + plan.archivos.Count + " archivos por poner, en " + plan.paquetes.Count + " paquetes por bajar");

                HacerSitio(juego, plan.archivos.Where(a => rutas.Contains(a.ruta)).Sum(a => a.bytes) + plan.bytes);
                LimpiarDescargas(obra, nuevo, plan);

                long total = plan.bytes, antes = 0;
                foreach (var p in plan.paquetes)
                {
                    long base_ = antes, tenia = Bajado(p, juego);
                    string zip = await Descargar(p, Parte(p, juego), (n, v) => avance?.Report(new Avance { paso = Paso.Descargando, hecho = Math.Max(0, base_ + n - tenia), total = total, porSegundo = v }), parar).ConfigureAwait(false);
                    Extraer(p, zip, nuevo, rutas, parar);
                    File.Delete(zip);
                    antes += p.bytes - tenia;
                }

                parar.ThrowIfCancellationRequested();
                avance?.Report(new Avance { paso = Paso.Instalando, hecho = 0, total = plan.archivos.Count });
                Cambiar(m, juego, nuevo, plan.archivos, avance);
                Directory.Delete(obra, true);
                Registro.Apuntar("Version " + m.version + " lista");
                return plan.archivos.Count;
            }
            catch (UnauthorizedAccessException e)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("Windows no deja escribir en esa carpeta. Cierra el juego, o elige otra en Instalación.");
            }
            catch (IOException e) when (EsDeDisco(e)) { throw new Fallo("No queda sitio en el disco."); }
            catch (DirectoryNotFoundException e)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("No se llega a la carpeta del juego. ¿Está conectado el disco?");
            }
            catch (IOException e)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("Hay un archivo en uso. Cierra el juego y vuelve a intentarlo.");
            }
        }

        /// <summary>Lanza un Fallo si no cabe.</summary>
        private static void HacerSitio(string juego, long bytes)
        {
            DriveInfo disco;
            try { disco = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(juego))); }
            catch (ArgumentException) { return; }   // una carpeta de red: no se puede saber
            if (disco.AvailableFreeSpace < bytes + 200L * 1024 * 1024)
                throw new Fallo("Hacen falta " + Tamano(bytes + 200L * 1024 * 1024) + " libres en " + disco.Name + " y quedan " + Tamano(disco.AvailableFreeSpace) + ".");
        }

        // Lo que quedara a medias de una version que ya no es la que se va a poner
        private static void LimpiarDescargas(string obra, string nuevo, Plan plan)
        {
            var valen = new HashSet<string>(plan.paquetes.Select(p => p.sha256));
            foreach (string f in Directory.GetFiles(obra))
                if (!valen.Contains(Path.GetFileNameWithoutExtension(f))) File.Delete(f);
            if (!Directory.Exists(nuevo)) return;
            foreach (string f in Directory.GetFiles(nuevo, "*", SearchOption.AllDirectories))
                if (!plan.bajados.Contains(f.Substring(nuevo.Length + 1).Replace('\\', '/'))) File.Delete(f);
        }

        // ---------- Descargar ----------

        private static async Task<string> Descargar(Paquete p, string destino, Action<long, double> va, CancellationToken parar)
        {
            int danadas = 0;
            for (int intento = 1; ; intento++)
            {
                long tenia = Largo(destino);
                try
                {
                    await Bajar(p, destino, va, parar).ConfigureAwait(false);
                    if (Manifiesto.Sha256(destino) == p.sha256) return destino;
                    File.Delete(destino);
                    Registro.Apuntar(p.archivo + ": ha llegado mal");
                    if (++danadas >= 3) throw new Fallo("La descarga llega dañada. Prueba más tarde.");
                }
                catch (Exception e) when (EsDeRed(e) && !parar.IsCancellationRequested && !EsDeDisco(e))
                {
                    Registro.Apuntar(p.archivo + ", intento " + intento + ": " + e.GetBaseException().Message);
                    if (Largo(destino) > tenia) intento = 1;   // se corta, pero avanza: no es para rendirse
                    if (intento >= 6) throw new Fallo("Se ha cortado la descarga. Al volver a intentarlo sigue donde estaba.", "", true);
                    await Task.Delay(Math.Min(15000, 1000 << intento), parar).ConfigureAwait(false);
                }
            }
        }

        private static long Largo(string f) => File.Exists(f) ? new FileInfo(f).Length : 0;

        private static bool EsDeDisco(Exception e) => e is IOException && ((e.HResult & 0xFFFF) == 112 || (e.HResult & 0xFFFF) == 39);

        private static async Task Bajar(Paquete p, string destino, Action<long, double> va, CancellationToken parar)
        {
            var f = new FileInfo(destino);
            long tengo = f.Exists ? f.Length : 0;
            if (tengo > p.bytes) { f.Delete(); tengo = 0; }
            if (tengo == p.bytes && tengo > 0) return;

            using (var pet = new HttpRequestMessage(HttpMethod.Get, p.url))
            {
                if (tengo > 0) pet.Headers.Range = new RangeHeaderValue(tengo, null);   // sigue donde estaba
                var responde = Http.SendAsync(pet, HttpCompletionOption.ResponseHeadersRead, parar);
                if (await Task.WhenAny(responde, Task.Delay(30000, parar)).ConfigureAwait(false) != responde)
                {
                    parar.ThrowIfCancellationRequested();
                    throw new HttpRequestException("30 s sin respuesta");
                }
                using (var r = await responde.ConfigureAwait(false))
                {
                    if (r.StatusCode == HttpStatusCode.NotFound) throw new Fallo("Falta un archivo en GitHub: " + p.archivo);
                    if (!r.IsSuccessStatusCode) throw new HttpRequestException("respuesta " + (int)r.StatusCode);
                    if (r.StatusCode != HttpStatusCode.PartialContent) tengo = 0;

                    using (var de = await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var a = new FileStream(destino, tengo > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    {
                        var trozo = new byte[1 << 17];
                        var reloj = Stopwatch.StartNew();
                        long marca = tengo;
                        double velocidad = 0;
                        while (true)
                        {
                            // Sin nada en 30 s, la conexion esta muerta aunque no lo diga
                            int n = await Leer(de, trozo, parar).ConfigureAwait(false);
                            if (n == 0) break;
                            a.Write(trozo, 0, n);
                            tengo += n;
                            if (reloj.ElapsedMilliseconds < 250) continue;
                            double v = (tengo - marca) / reloj.Elapsed.TotalSeconds;
                            velocidad = velocidad == 0 ? v : velocidad * 0.7 + v * 0.3;
                            marca = tengo;
                            reloj.Restart();
                            va(tengo, velocidad);
                        }
                    }
                    if (tengo < p.bytes) throw new HttpRequestException("se ha cortado en " + tengo + " de " + p.bytes);
                }
            }
        }

        private static async Task<int> Leer(Stream de, byte[] trozo, CancellationToken parar)
        {
            var leer = de.ReadAsync(trozo, 0, trozo.Length, parar);
            if (await Task.WhenAny(leer, Task.Delay(30000, parar)).ConfigureAwait(false) != leer)
            {
                parar.ThrowIfCancellationRequested();
                de.Dispose();
                try { await leer.ConfigureAwait(false); } catch (Exception) { }
                throw new HttpRequestException("30 s sin recibir nada");
            }
            return await leer.ConfigureAwait(false);
        }

        // ---------- Extraer y poner ----------

        private static void Extraer(Paquete p, string zip, string nuevo, HashSet<string> hacenFalta, CancellationToken parar)
        {
            var esperados = p.archivos.Where(a => hacenFalta.Contains(a.ruta)).ToDictionary(a => a.ruta);
            using (var z = ZipFile_Abrir(zip))
                foreach (var e in z.Entries)
                {
                    if (!esperados.TryGetValue(e.FullName, out var a)) continue;   // solo lo que esta en la lista
                    parar.ThrowIfCancellationRequested();
                    string destino = Local(nuevo, a.ruta);
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    using (var de = e.Open())
                    using (var hacia = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                        de.CopyTo(hacia, 1 << 20);
                    if (Huella(new FileInfo(destino), true) != a.sha256) throw new Fallo("El paquete " + p.nombre + " no trae lo que dice. Avisa a quien lo publicó.");
                    esperados.Remove(a.ruta);
                }
            if (esperados.Count > 0) throw new Fallo("Al paquete " + p.nombre + " le falta " + esperados.Keys.First() + ". Avisa a quien lo publicó.");
        }

        private static ZipArchive ZipFile_Abrir(string zip) => new ZipArchive(new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20), ZipArchiveMode.Read);

        private static void Cambiar(Manifiesto m, string juego, string nuevo, List<Archivo> mal, IProgress<Avance> avance)
        {
            var antes = LeerInstalado(juego);
            // Sin ficha mientras se cambia: si se va la luz a medias, la proxima vez se comprueba todo
            File.Delete(Ficha(juego));

            int n = 0;
            foreach (var a in mal)
            {
                string destino = Local(juego, a.ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(destino));
                if (File.Exists(destino)) { File.SetAttributes(destino, FileAttributes.Normal); File.Delete(destino); }
                File.Move(Local(nuevo, a.ruta), destino);
                if (++n % 10 == 0) avance?.Report(new Avance { paso = Paso.Instalando, hecho = n, total = mal.Count });
            }

            // Lo que esta version ya no trae. Solo lo que puso el launcher: nada que no sea suyo
            var ahora = new HashSet<string>(m.Archivos.Select(a => a.ruta));
            foreach (var viejo in antes?.archivos ?? new List<ArchivoPuesto>())
                if (!ahora.Contains(viejo.ruta) && Manifiesto.RutaSegura(viejo.ruta)) BorrarYSuCarpeta(Local(juego, viejo.ruta), juego);

            Json.EscribirArchivo(Ficha(juego), new Instalado
            {
                id = m.id, version = m.version, launcher = Instalacion.ExeLauncher,
                archivos = m.Archivos.Select(a =>
                {
                    var f = new FileInfo(Local(juego, a.ruta));
                    return new ArchivoPuesto { ruta = a.ruta, bytes = f.Length, fecha = f.LastWriteTimeUtc.Ticks, sha256 = a.sha256 };
                }).ToList()
            });
        }

        private static void BorrarYSuCarpeta(string archivo, string hasta)
        {
            if (File.Exists(archivo)) File.Delete(archivo);
            string d = Path.GetDirectoryName(archivo);
            while (d.Length > hasta.Length && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any())
            {
                Directory.Delete(d);
                d = Path.GetDirectoryName(d);
            }
        }

        /// <summary>Quita el juego: solo los archivos que puso el launcher. Lo que haya anadido el jugador se queda.</summary>
        public static void Quitar(string juego)
        {
            var puesto = LeerInstalado(juego);
            foreach (var a in puesto?.archivos ?? new List<ArchivoPuesto>())
                if (Manifiesto.RutaSegura(a.ruta)) BorrarYSuCarpeta(Local(juego, a.ruta), juego);
            string nuestra = Path.Combine(juego, Nuestra);
            if (Directory.Exists(nuestra)) Directory.Delete(nuestra, true);
            if (Directory.Exists(juego) && !Directory.EnumerateFileSystemEntries(juego).Any()) Directory.Delete(juego);
        }

        // ---------- Llevarlo a otra carpeta ----------

        /// <summary>
        /// Lleva el juego a otra carpeta, y lo que hubiera a medio descargar. Si falla o se para,
        /// todo sigue donde estaba. Al terminar, en la de antes hay que llamar a Quitar.
        /// </summary>
        public static Task Mover(string de, string a, IProgress<Avance> avance, CancellationToken parar) => Task.Run(() =>
        {
            var puesto = LeerInstalado(de);
            if (puesto == null && HayJuego(de)) throw new Fallo("Antes hay que terminar la instalación.");
            // En el mismo disco basta con cambiarlo de sitio; a otro hay que copiarlo
            bool mismo = string.Equals(Path.GetPathRoot(Path.GetFullPath(de)), Path.GetPathRoot(Path.GetFullPath(a)), StringComparison.OrdinalIgnoreCase);
            var fichas = (puesto?.archivos ?? new List<ArchivoPuesto>()).Where(x => Manifiesto.RutaSegura(x.ruta)).ToDictionary(x => x.ruta);
            var rutas = fichas.Keys.Concat(EnObra(de)).Where(r => File.Exists(Local(de, r))).ToList();
            var hechos = new List<string>();
            try
            {
                long total = rutas.Sum(r => new FileInfo(Local(de, r)).Length), hecho = 0;
                if (!mismo) HacerSitio(a, total);
                var reloj = Stopwatch.StartNew();
                long aviso = 0;
                foreach (string r in rutas)
                {
                    parar.ThrowIfCancellationRequested();
                    string desde = Local(de, r), hasta = Local(a, r);
                    Directory.CreateDirectory(Path.GetDirectoryName(hasta));
                    var origen = new FileInfo(desde);
                    long bytes = origen.Length, fecha = origen.LastWriteTimeUtc.Ticks;
                    if (mismo)
                    {
                        if (File.Exists(hasta)) File.Delete(hasta);
                        File.Move(desde, hasta);
                        hechos.Add(r);
                    }
                    else
                    {
                        hechos.Add(r);
                        Copiar(desde, hasta, n =>
                        {
                            parar.ThrowIfCancellationRequested();
                            if (reloj.ElapsedMilliseconds - aviso < 100) return;
                            aviso = reloj.ElapsedMilliseconds;
                            avance?.Report(new Avance { paso = Paso.Moviendo, hecho = hecho + n, total = total, porSegundo = (hecho + n) / reloj.Elapsed.TotalSeconds });
                        });
                    }
                    hecho += bytes;
                    if (!fichas.TryGetValue(r, out var x)) continue;
                    // Cada disco redondea las fechas a su manera. Si el archivo ya no era el que
                    // puso el launcher, sin fecha: que se note y se compruebe
                    x.fecha = x.fecha == fecha && x.bytes == bytes ? new FileInfo(hasta).LastWriteTimeUtc.Ticks : 0;
                }
                if (puesto != null) Json.EscribirArchivo(Ficha(a), puesto);
                if (rutas.Count > 0) Registro.Apuntar("Juego llevado de " + de + " a " + a);
            }
            catch (Exception e)
            {
                foreach (string r in hechos)
                    try
                    {
                        if (mismo) File.Move(Local(a, r), Local(de, r));
                        BorrarYSuCarpeta(Local(a, r), a);
                    }
                    catch (Exception x) { Registro.Apuntar("Al deshacer: " + x.Message); }
                try { if (Directory.Exists(a) && !Directory.EnumerateFileSystemEntries(a).Any()) Directory.Delete(a); } catch (Exception) { }
                if (e is OperationCanceledException || e is Fallo) throw;
                Registro.Apuntar(e.ToString());
                throw new Fallo(EsDeDisco(e) ? "No queda sitio en ese disco. El juego sigue donde estaba." : "No se ha podido llevar el juego ahí. Sigue donde estaba.");
            }
        });

        private static IEnumerable<string> EnObra(string juego) =>
            Directory.Exists(Obra(juego)) ? Directory.GetFiles(Obra(juego), "*", SearchOption.AllDirectories).Select(f => f.Substring(juego.TrimEnd('\\').Length + 1).Replace('\\', '/')) : new string[0];

#if DEBUG
        /// <summary>Pruebas: milisegundos de espera por cada mega copiado.</summary>
        public static int Freno;
#endif

        private static void Copiar(string de, string a, Action<long> va)
        {
            using (var x = new FileStream(de, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            using (var y = new FileStream(a, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                y.SetLength(x.Length);   // si no cabe, que se sepa ya
                var trozo = new byte[1 << 20];
                long hecho = 0;
                int n;
                while ((n = x.Read(trozo, 0, trozo.Length)) > 0)
                {
                    y.Write(trozo, 0, n);
                    hecho += n;
#if DEBUG
                    if (Freno > 0) Thread.Sleep(Freno);
#endif
                    va(hecho);
                }
                if (hecho != y.Length) throw new IOException("Copia incompleta: " + de);
            }
        }

        // ---------- El propio launcher ----------

        /// <summary>Baja el launcher nuevo y se cambia por el. True si hay que volver a arrancar.</summary>
        public static async Task<bool> RenovarLauncher(ArchivoLauncher l)
        {
            if (l == null || !Version.TryParse(l.version, out var v) || v <= Rutas.Version || !(l.url ?? "").StartsWith(OrigenValido)) return false;
            string exe = Rutas.Exe, nuevo = exe + ".nuevo", viejo = exe + ".viejo";
            try
            {
                using (var tope = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                using (var r = await Http.GetAsync(l.url, tope.Token))
                {
                    r.EnsureSuccessStatusCode();
                    File.WriteAllBytes(nuevo, await r.Content.ReadAsByteArrayAsync());
                }
                if (Manifiesto.Sha256(nuevo) != l.sha256) { File.Delete(nuevo); Registro.Apuntar("El launcher nuevo ha llegado mal"); return false; }

                // Windows no deja borrar un programa abierto, pero si cambiarle el nombre
                if (File.Exists(viejo)) File.Delete(viejo);
                File.Move(exe, viejo);
                try { File.Move(nuevo, exe); }
                catch (Exception) { File.Move(viejo, exe); throw; }
                Registro.Apuntar("Launcher " + Rutas.Version + " -> " + l.version);
                return true;
            }
            catch (Exception e)
            {
                Registro.Apuntar("No se pudo renovar el launcher: " + e.Message);
                try { File.Delete(nuevo); } catch (Exception) { }
                return false;
            }
        }

        public static string Tamano(long bytes) =>
            bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString("0.0") + " GB" : Math.Max(1, bytes >> 20) + " MB";
    }
}
