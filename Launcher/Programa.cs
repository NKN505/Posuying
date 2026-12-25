using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Posuying.Launcher
{
    // Arranque del launcher.
    //
    //   (sin nada)              abre la ventana
    //   -desinstalar            la abre preguntando si se quiere desinstalar (lo usa Windows)
    //   -actualizado            acaba de cambiarse por uno mas nuevo: espera a que se cierre el viejo
    //   -limpiar <c> <d> <n>    lo ultimo de desinstalar, sin ventana (ver Instalacion.Desinstalar)
    //
    // Solo en la version de pruebas (dotnet build -c Debug), para probarlo sin tocar el equipo:
    //
    //   -pruebas <carpeta>      todo lo que guarda va a esa carpeta
    //   -servidor <direccion>   busca las versiones ahi y no en GitHub
    //   -anonima <perfil>       usa la sesion anonima de ese perfil del juego
    //   -freno <ms>             mover el juego va mas despacio
    //   -fuera                  la ventana, fuera de la pantalla y sin quitar el foco
    public static class Programa
    {
        private static string _nombre = "PosuyingLauncher";

        [STAThread]
        public static void Main(string[] args)
        {
            // Los numeros, a la espanola: 1,4 GB
            CultureInfo.DefaultThreadCurrentCulture = Thread.CurrentThread.CurrentCulture = new CultureInfo("es-ES");
#if DEBUG
            PonerPruebas(args);
#endif
            if (args.Length == 4 && args[0] == "-limpiar") { Rutas.Datos = args[2]; Limpiar(args[1], args[3]); return; }

            bool renovado = args.Contains("-actualizado");
            using (var unico = new Mutex(false, _nombre))
            using (var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, _nombre + ".Mostrar"))
            {
                if (!Coger(unico, renovado ? 15000 : 0))
                {
                    AllowSetForegroundWindow(-1);   // que la otra pueda ponerse delante
                    mostrar.Set();
                    return;
                }

                Instalacion.Leer();
                string mejor = Instalacion.MejorElInstalado();
                if (mejor != null)
                {
                    unico.ReleaseMutex();
                    Process.Start(new ProcessStartInfo(mejor, string.Join(" ", args)) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(mejor) });
                    return;
                }
                if (renovado) QuitarViejo();
                Registro.Apuntar("Launcher " + Rutas.Version.ToString(3) + " en " + Path.GetDirectoryName(Rutas.Exe));

                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/PosuyingLauncher;component/Interfaz/Estilos.xaml", UriKind.Relative) });
                app.DispatcherUnhandledException += (s, e) =>
                {
                    Registro.Apuntar(e.Exception.ToString());
                    MessageBox.Show("Algo ha fallado en el launcher:\n\n" + e.Exception.Message + "\n\nEl detalle está en " + Rutas.Registro,
                                    "Posuying", MessageBoxButton.OK, MessageBoxImage.Warning);
                    e.Handled = true;
                };

                var ventana = new Ventana(new Motor(renovado), args.Contains("-desinstalar"));
#if DEBUG
                Pruebas.Preparar(ventana, args);
#endif
                var espera = ThreadPool.RegisterWaitForSingleObject(mostrar, (s, t) => app.Dispatcher.BeginInvoke(new Action(ventana.Mostrar)), null, -1, false);
                app.Run(ventana);
                espera.Unregister(null);
                unico.ReleaseMutex();
            }
        }

        private static bool Coger(Mutex unico, int espera)
        {
            try { return unico.WaitOne(espera); }
            catch (AbandonedMutexException) { return true; }   // el anterior se cerro de golpe
        }

        /// <summary>Tras renovarse: arranca el nuevo, que espera a que este se cierre.</summary>
        public static void Reiniciar()
        {
            string args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Where(a => a != "-actualizado").Select(a => a.Contains(" ") ? "\"" + a + "\"" : a).Concat(new[] { "-actualizado" }));
            Process.Start(new ProcessStartInfo(Rutas.Exe, args) { UseShellExecute = false });
            Application.Current.Shutdown();
        }

        private static void QuitarViejo()
        {
            for (int i = 0; i < 20; i++)
                try { File.Delete(Rutas.Exe + ".viejo"); return; }
                catch (Exception) { Thread.Sleep(100); }   // aun se esta cerrando
        }

        private static void Limpiar(string carpeta, string proceso)
        {
            try { Process.GetProcessById(int.Parse(proceso)).WaitForExit(20000); }
            catch (Exception) { }   // ya se habia cerrado
            Instalacion.Limpiar(carpeta);
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int proceso);

#if DEBUG
        private static void PonerPruebas(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
                switch (args[i])
                {
                    case "-pruebas": Rutas.Aislar(args[i + 1]); _nombre = "PosuyingLauncherPruebas" + args[i + 1].GetHashCode(); break;
                    case "-servidor": Versiones.Descargas = args[i + 1] + "/releases/latest/download/"; Versiones.OrigenValido = args[i + 1] + "/releases/download/"; break;
                    case "-freno": Versiones.Freno = int.Parse(args[i + 1]); break;
                    case "-anonima": Cuenta.PerfilJuego = args[i + 1]; Cuenta.AdmitirAnonimas = true; break;
                }
        }
#endif
    }
}
