using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    // Abrir el juego y enterarse de cuando se cierra.
    public static class Juego
    {
        private static Process _proceso;

        public static bool Abierto
        {
            get
            {
                if (_proceso != null) return !_proceso.HasExited;
                _proceso = Buscar();
                return _proceso != null;
            }
        }

        // Por si se abrio antes que el launcher (o el launcher se cerro con el juego en marcha)
        private static Process Buscar()
        {
            foreach (var p in Process.GetProcessesByName("Posuying"))
                try { if (string.Equals(p.MainModule.FileName, Instalacion.ExeJuego, StringComparison.OrdinalIgnoreCase)) return p; }
                catch (Exception) { }
            return null;
        }

        /// <summary>
        /// Lo abre con la sesion ya iniciada. Va por variables de entorno y no en la linea de
        /// comandos, que la ve cualquiera en el Administrador de tareas.
        /// </summary>
        public static async Task Abrir()
        {
            var i = new ProcessStartInfo(Instalacion.ExeJuego) { UseShellExecute = false, WorkingDirectory = Instalacion.Juego };
            i.EnvironmentVariables["POSUYING_LAUNCHER"] = Instalacion.ExeLauncher;
#if DEBUG
            if (Cuenta.AdmitirAnonimas) i.Arguments = "-profile lanzador";   // que no pise la sesion de verdad de este PC
#endif
            if (Cuenta.Conectada)
                try { i.EnvironmentVariables["POSUYING_SESION"] = await Cuenta.ParaElJuego(); }
                catch (Fallo f) { Registro.Apuntar("Se abre sin pasarle la sesion: " + f.Message); }   // usara la de la ultima vez
            try { _proceso = Process.Start(i); }
            catch (Exception e)
            {
                Registro.Apuntar(e.ToString());
                throw new Fallo("No se ha podido abrir el juego. Prueba «Verificar archivos» en Instalación.");
            }
            Registro.Apuntar("Juego abierto");
        }

        /// <summary>Espera a que se vea su ventana (o a que pase un rato).</summary>
        public static async Task EsperarVentana()
        {
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(500);
                try
                {
                    if (_proceso == null || _proceso.HasExited) return;
                    _proceso.Refresh();
                    if (_proceso.MainWindowHandle != IntPtr.Zero) return;
                }
                catch (Exception) { return; }
            }
        }

        /// <summary>Espera a que se cierre. True si se ha cerrado bien.</summary>
        public static async Task<bool> EsperarFin()
        {
            var p = _proceso;
            if (p == null) return true;
            await Task.Run(() => p.WaitForExit());
            int codigo = 0;
            try { codigo = p.ExitCode; } catch (Exception) { }   // no lo abrimos nosotros
            _proceso = null;
            Registro.Apuntar("Juego cerrado (" + codigo + ")");
            return codigo == 0;
        }

        /// <summary>El registro del juego: lo que hay que mandar si algo falla.</summary>
        public static string CarpetaRegistro => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "DefaultCompany", "Posuying");
    }
}
