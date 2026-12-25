using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Posuying.Launcher
{
    // INSTALACION: en que carpeta esta el juego (y cambiarlo de disco), verificar los archivos y desinstalar.
    public partial class PaginaInstalacion : Grid, IPagina
    {
        private readonly Motor _motor;
        private readonly Ventana _ventana;

        public bool AccesoEscritorio => acceso.IsChecked == true;

        public PaginaInstalacion(Motor motor, Ventana ventana)
        {
            _motor = motor;
            _ventana = ventana;
            InitializeComponent();
            launcher.Text = "Launcher " + Rutas.Version.ToString(3);
        }

        public void Mostrar() { }

        public void Pintar()
        {
            bool hecha = Instalacion.Hecha;
            bool libre = !_motor.Trabajando && !_motor.Jugando && !_motor.Abriendo;
            carpeta.Text = Instalacion.Juego;
            carpeta.ToolTip = Instalacion.Juego;
            cambiar.IsEnabled = libre;
            abrir.Visibility = _motor.HayJuego ? Visibility.Visible : Visibility.Collapsed;
            pista.Text = _motor.Instalada != null && hecha
                ? "Puedes llevarlo a otro disco o, si ya tienes otra copia, elegir su carpeta."
                : "Si ya tienes el juego en otro sitio, elige su carpeta y no se vuelve a descargar.";
            antes.Visibility = hecha ? Visibility.Collapsed : Visibility.Visible;
            despues.Visibility = quitar.Visibility = hecha ? Visibility.Visible : Visibility.Collapsed;
            verificar.IsEnabled = _motor.HayJuego && _motor.Publicada != null && libre;
            quitar.IsEnabled = libre;
            if (!hecha) sitio.Text = Sitio();
        }

        private string Sitio()
        {
            string libre = "";
            try { var d = new DriveInfo(Path.GetPathRoot(Instalacion.Juego)); libre = "Libres en " + d.Name.TrimEnd('\\') + "  " + Versiones.Tamano(d.AvailableFreeSpace); }
            catch (Exception) { }
            var m = _motor.Publicada;
            return (m != null ? "Ocupa  " + Versiones.Tamano(m.BytesInstalado) + "\n" : "") + libre;
        }

        private async void AlCambiar(object s, RoutedEventArgs e)
        {
            string elegida = DialogoCarpeta.Elegir(_ventana, "¿Dónde quieres tener Posuying?", Instalacion.Juego);
            if (elegida == null) return;
            try { await Cambiar(Instalacion.Proponer(elegida)); }
            catch (Fallo f) { await _ventana.Decir("Ahí no puede ser", f.Message); }
            _motor.Repintar();
        }

        private async Task Cambiar(string nueva)
        {
            string vieja = Instalacion.Juego;
            if (Instalacion.Iguales(nueva, vieja)) return;
            Instalacion.Probar(nueva);

            if (Versiones.HayJuego(nueva))
            {
                bool otra = _motor.Instalada != null;
                await _motor.Usar(nueva);
                // La de antes solo sobra si esta ya sirve
                if (otra && _motor.Instalada != null && _motor.Pendientes == 0 &&
                    await _ventana.Preguntar("¿Borrar la otra copia?", "El juego también está en " + vieja + ". Ya no hace falta.", "BORRARLA", "DEJARLA"))
                    await _motor.Borrar(vieja);
                return;
            }
            if (_motor.Instalada != null &&
                !await _ventana.Preguntar("¿Mover el juego?", "Pasa a " + nueva + ". Si cambia de disco, tarda un poco.", "MOVER", "CANCELAR")) return;
            await _motor.Mover(nueva);
        }

        private void AlAbrir(object s, RoutedEventArgs e) => Ventana.Abrir(Instalacion.Juego);
        private void AlRegistro(object s, RoutedEventArgs e) => Ventana.Abrir(Directory.Exists(Juego.CarpetaRegistro) ? Juego.CarpetaRegistro : Rutas.Datos);
        private async void AlVerificar(object s, RoutedEventArgs e) => await _motor.Poner(true);
        private async void AlDesinstalar(object s, RoutedEventArgs e) => await _ventana.Desinstalar();
    }
}
