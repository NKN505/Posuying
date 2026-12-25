using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Posuying.Launcher
{
    // Donde esta cada cosa:
    //
    //   %LOCALAPPDATA%\Programs\Posuying\PosuyingLauncher.exe   el launcher, siempre ahi
    //   <la carpeta que elija el jugador>\Posuying.exe ...      el juego, en el disco que sea
    //   <esa carpeta>\_launcher\                                que version hay y lo que se esta bajando
    //
    // Sin permisos de administrador: accesos directos y "Aplicaciones instaladas" solo de
    // este usuario de Windows.
    public static class Instalacion
    {
        public class Preferencias { public string juego, version; }

        private const string NombreExe = "PosuyingLauncher.exe";

        public static string ExeLauncher => Path.Combine(Rutas.Programa, NombreExe);
        /// <summary>La carpeta del juego.</summary>
        public static string Juego { get; private set; }
        public static string ExeJuego => Path.Combine(Juego, "Posuying.exe");
        /// <summary>La ultima version que se instalo, este o no todavia (null si ninguna).</summary>
        public static string Ultima { get; private set; }
        /// <summary>El launcher ya esta puesto en su sitio.</summary>
        public static bool Hecha { get; private set; }

        /// <summary>El disco de la carpeta del juego no esta conectado (null si esta).</summary>
        public static string DiscoQueFalta
        {
            get
            {
                string raiz = Path.GetPathRoot(Juego);
                return Directory.Exists(raiz) ? null : raiz.TrimEnd('\\');
            }
        }

        public static void Leer()
        {
            Hecha = File.Exists(ExeLauncher);
            var p = Json.LeerArchivo<Preferencias>(Rutas.Preferencias);
            string j = p?.juego;
            Ultima = p?.version;
            Juego = string.IsNullOrEmpty(j) ? Path.Combine(Rutas.Programa, "Juego") : j;
        }

        /// <summary>
        /// Se ha abierto el launcher descargado, pero ya hay uno instalado: mejor ese (y si es
        /// mas viejo, se pone al dia). Devuelve cual hay que abrir, o null para seguir con este.
        /// </summary>
        public static string MejorElInstalado()
        {
            if (!Hecha || Iguales(Rutas.Exe, ExeLauncher)) return null;
            try
            {
                if (new Version(FileVersionInfo.GetVersionInfo(ExeLauncher).FileVersion) < Rutas.Version) File.Copy(Rutas.Exe, ExeLauncher, true);
                return ExeLauncher;
            }
            catch (Exception e) { Registro.Apuntar("No se pudo usar el instalado: " + e.Message); return null; }
        }

        public static bool Iguales(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        // ---------- Elegir carpeta ----------

        /// <summary>
        /// De la carpeta que ha senalado el jugador, la que toca usar: si el juego ya esta ahi
        /// (o justo dentro), esa; si hay otras cosas, una nueva dentro para no mezclarlo.
        /// </summary>
        public static string Proponer(string elegida)
        {
            try
            {
                elegida = Path.GetFullPath(elegida);
                foreach (string c in new[] { elegida, Path.Combine(elegida, "Posuying"), Path.Combine(elegida, "Juego") })
                    if (Versiones.HayJuego(c)) return c;
                // La que ya se usa, aunque aun no tenga el juego entero
                if (Iguales(elegida, Juego) || Iguales(Path.Combine(elegida, "Posuying"), Juego)) return Juego;
                bool raiz = Path.GetPathRoot(elegida).Length >= elegida.Length;
                bool vacia = !Directory.Exists(elegida) || !Directory.EnumerateFileSystemEntries(elegida).Any();
                return vacia && !raiz ? elegida : Path.Combine(elegida, "Posuying");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                Registro.Apuntar(elegida + ": " + e.Message);
                throw new Fallo("Windows no deja usar esa carpeta. Elige otra.");
            }
        }

        /// <summary>Lanza un Fallo si ahi no se puede poner el juego.</summary>
        public static void Probar(string carpeta)
        {
            // Una dentro de otra: al borrar la vieja se iria tambien la nueva
            string a = Path.GetFullPath(carpeta).TrimEnd('\\') + "\\", b = Path.GetFullPath(Juego).TrimEnd('\\') + "\\";
            if (Versiones.HayJuego(Juego) && a.StartsWith(b, StringComparison.OrdinalIgnoreCase) && !Iguales(a, b))
                throw new Fallo("Esa carpeta está dentro de la del juego. Elige otra.");
            bool nueva = !Directory.Exists(carpeta);
            try
            {
                Directory.CreateDirectory(carpeta);
                string prueba = Path.Combine(carpeta, "prueba-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(prueba, "");
                File.Delete(prueba);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                Registro.Apuntar(carpeta + ": " + e.Message);
                throw new Fallo("Windows no deja escribir ahí. Elige otra carpeta.");
            }
            finally
            {
                try { if (nueva && Directory.Exists(carpeta)) Directory.Delete(carpeta); } catch (Exception) { }
            }
        }

        public static void Elegir(string carpeta)
        {
            Juego = Path.GetFullPath(carpeta);
            if (!Versiones.HayJuego(Juego)) Ultima = null;   // una carpeta nueva: aqui aun no se ha instalado nada
            Guardar();
            Registro.Apuntar("Carpeta del juego: " + Juego);
        }

        private static void Guardar() => Json.EscribirArchivo(Rutas.Preferencias, new Preferencias { juego = Juego, version = Ultima });

        // ---------- Instalar ----------

        /// <summary>Deja el launcher en su sitio, con sus accesos directos.</summary>
        public static void Preparar(bool escritorio)
        {
            Probar(Juego);
            try
            {
                Directory.CreateDirectory(Rutas.Programa);
                if (!Iguales(Rutas.Exe, ExeLauncher)) File.Copy(Rutas.Exe, ExeLauncher, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("No se ha podido instalar el launcher. Cierra el que esté abierto y repite.");
            }
            Elegir(Juego);
            Hecha = true;

            Acceso(Rutas.MenuInicio);
            if (escritorio) Acceso(Rutas.Escritorio);
            using (var k = Registry.CurrentUser.CreateSubKey(Rutas.ClaveDesinstalar))
            {
                k.SetValue("DisplayName", "Posuying");
                k.SetValue("DisplayIcon", ExeLauncher);
                k.SetValue("InstallLocation", Rutas.Programa);
                k.SetValue("UninstallString", "\"" + ExeLauncher + "\" -desinstalar");
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
        }

        /// <summary>La version que queda puesta. Es lo que se ve en Configuracion > Aplicaciones instaladas.</summary>
        public static void ApuntarVersion(string version, long bytes)
        {
            Ultima = version;
            Guardar();
            using (var k = Registry.CurrentUser.OpenSubKey(Rutas.ClaveDesinstalar, true))
            {
                k?.SetValue("DisplayVersion", version);
                k?.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
            }
        }

        private static string RutaAcceso(string sitio) => Path.Combine(sitio, "Posuying.lnk");

        private static void Acceso(string sitio)
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic a = shell.CreateShortcut(RutaAcceso(sitio));
                a.TargetPath = ExeLauncher;
                a.WorkingDirectory = Rutas.Programa;
                a.IconLocation = ExeLauncher + ",0";
                a.Description = "Posuying";
                a.Save();
            }
            catch (Exception e) { Registro.Apuntar("No se pudo crear el acceso directo: " + e.Message); }
        }

        // Solo si es el nuestro: que no se borre un acceso directo que apunte a otra copia
        private static void QuitarAcceso(string sitio)
        {
            try
            {
                string ruta = RutaAcceso(sitio);
                if (!File.Exists(ruta)) return;
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                if (Iguales((string)shell.CreateShortcut(ruta).TargetPath, ExeLauncher)) File.Delete(ruta);
            }
            catch (Exception e) { Registro.Apuntar("No se pudo quitar el acceso directo: " + e.Message); }
        }

        // ---------- Desinstalar ----------

        /// <summary>
        /// Quita el juego, los accesos directos y lo que guarda el launcher, y cierra la sesion.
        /// Los ajustes del juego se quedan, por si se vuelve a instalar.
        /// </summary>
        public static void Desinstalar()
        {
            try { Versiones.Quitar(Juego); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("Hay un archivo en uso. Cierra el juego y vuelve a intentarlo.");
            }
            QuitarAcceso(Rutas.MenuInicio);
            QuitarAcceso(Rutas.Escritorio);
            Registry.CurrentUser.DeleteSubKeyTree(Rutas.ClaveDesinstalar, false);
            Cuenta.Salir();

            if (!Iguales(Rutas.Exe, ExeLauncher)) { Limpiar(Rutas.Programa); return; }
            // Un programa abierto no se puede borrar a si mismo: lo hace una copia suya desde
            // la carpeta temporal, cuando este se cierre (ver Programa, "-limpiar")
            string copia = Path.Combine(Path.GetTempPath(), "PosuyingDesinstalar.exe");
            File.Copy(Rutas.Exe, copia, true);
            Process.Start(new ProcessStartInfo(copia, "-limpiar \"" + Rutas.Programa + "\" \"" + Rutas.Datos + "\" " + Process.GetCurrentProcess().Id)
            { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        /// <summary>Lo ultimo: el propio launcher y su carpeta (solo si no queda nada mas dentro).</summary>
        public static void Limpiar(string programa)
        {
            string exe = Path.Combine(programa, NombreExe);
            foreach (string f in new[] { exe, exe + ".viejo", exe + ".nuevo", Rutas.Preferencias, Rutas.UltimaVersion, Rutas.Registro })
                try { File.Delete(f); } catch (Exception) { }
            foreach (string d in new[] { programa, Rutas.Datos })
                try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (Exception) { }
        }
    }
}
