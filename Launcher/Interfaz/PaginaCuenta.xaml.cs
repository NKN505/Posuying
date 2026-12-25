using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Posuying.Launcher
{
    // CUENTA: entrar o crear una, ver si tiene licencia, canjear un codigo y, si es de las que
    // pueden, crear codigos nuevos. Es la misma cuenta del juego en el movil y el navegador.
    public partial class PaginaCuenta : Grid, IPagina
    {
        private readonly Motor _motor;
        private bool _nueva;            // creando cuenta, y no entrando
        private bool _ocupada;
        private List<string> _creados = new List<string>();

        public PaginaCuenta(Motor motor)
        {
            _motor = motor;
            InitializeComponent();
        }

        public void Mostrar()
        {
            mensaje.Text = "";
            if (!Cuenta.Conectada) Dispatcher.BeginInvoke(new Action(() => (usuario.Text == "" ? usuario : Clave).Focus()), DispatcherPriority.Input);
        }

        private Control Clave => claveVista.Visibility == Visibility.Visible ? (Control)claveVista : clave;

        public void Pintar()
        {
            fuera.Visibility = Cuenta.Conectada ? Visibility.Collapsed : Visibility.Visible;
            dentro.Visibility = Cuenta.Conectada ? Visibility.Visible : Visibility.Collapsed;
            if (Cuenta.Conectada) PintarDentro(); else PintarFuera();
        }

        // ---------- Sin sesion ----------

        private void PintarFuera()
        {
            fueraTexto.Text = _motor.CuentaPendiente ? "Entrando en tu cuenta…"
                : Cuenta.Recordada ? "No hay conexión para entrar en tu cuenta. Puedes jugar igualmente: el juego lo volverá a intentar."
                : _nueva ? "De 8 a 30 caracteres, con mayúscula, minúscula, número y símbolo. Apúntala: no se puede recuperar."
                : "La misma cuenta en el PC, el móvil y el navegador.";
            entrar.Content = _ocupada ? "UN MOMENTO…" : _nueva ? "CREAR CUENTA" : "ENTRAR";
            cambiar.Content = _nueva ? "Ya tengo cuenta" : "Crear una cuenta";
            entrar.IsEnabled = cambiar.IsEnabled = usuario.IsEnabled = clave.IsEnabled = claveVista.IsEnabled = !_ocupada && !_motor.CuentaPendiente;
        }

        private void AlCambiar(object s, RoutedEventArgs e)
        {
            _nueva = !_nueva;
            fueraError.Text = "";
            PintarFuera();
            (usuario.Text == "" ? usuario : Clave).Focus();
        }

        private void AlVer(object s, RoutedEventArgs e)
        {
            bool vista = ver.IsChecked == true;
            if (vista) claveVista.Text = clave.Password; else clave.Password = claveVista.Text;
            claveVista.Visibility = vista ? Visibility.Visible : Visibility.Collapsed;
            clave.Visibility = vista ? Visibility.Collapsed : Visibility.Visible;
        }

        private void AlTeclear(object s, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            if (s == usuario) Clave.Focus(); else AlEntrar(s, e);
        }

        private async void AlEntrar(object s, RoutedEventArgs e)
        {
            if (_ocupada) return;
            _ocupada = true;
            fueraError.Text = "";
            PintarFuera();
            string error = await _motor.Entrar(usuario.Text, ver.IsChecked == true ? claveVista.Text : clave.Password, _nueva);
            _ocupada = false;
            fueraError.Text = error ?? "";
            if (error == null)
            {
                // La contrasena no se queda por ahi escrita
                clave.Password = claveVista.Text = "";
                _nueva = false;
            }
            Pintar();
            if (error != null) Clave.Focus();
        }

        // ---------- Con sesion ----------

        private void PintarDentro()
        {
            nombre.Text = Cuenta.Usuario;
            string color, texto, mas = "";
            bool falla = false;
            if (_motor.ComprobandoLicencia) { color = "TextoTenue"; texto = "Comprobando la licencia…"; }
            else if (Licencia.Comprobada && Licencia.Tiene) { color = "Ok"; texto = "Versión completa"; mas = "Vale en PC, móvil y navegador."; }
            else if (Licencia.Comprobada) { color = "Aviso"; texto = "Esta cuenta no tiene licencia"; mas = "Si tienes un código, canjéalo aquí."; }
            else if (_motor.Jugando) { color = "TextoTenue"; texto = "Se comprueba al cerrar el juego"; }
            else { color = "Error"; texto = _motor.ErrorLicencia ?? "Licencia sin comprobar"; falla = _motor.ErrorLicencia != null; }

            punto.Fill = (Brush)FindResource(color);
            licencia.Text = texto;
            licenciaMas.Text = mas;
            licenciaMas.Visibility = mas == "" ? Visibility.Collapsed : Visibility.Visible;
            otraVez.Visibility = falla ? Visibility.Visible : Visibility.Collapsed;
            canje.Visibility = Licencia.Comprobada && !Licencia.Tiene ? Visibility.Visible : Visibility.Collapsed;
            admin.Visibility = Licencia.EsAdmin ? Visibility.Visible : Visibility.Collapsed;
            codigos.Visibility = copiar.Visibility = _creados.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            codigos.Text = string.Join("\n", _creados);
            // Con el juego abierto no se toca la licencia (ver Licencia)
            canjear.IsEnabled = codigo.IsEnabled = crear.IsEnabled = !_ocupada && !_motor.Jugando;
        }

        private async void AlReintentar(object s, RoutedEventArgs e) => await _motor.ComprobarLicencia();

        private void AlTeclearCodigo(object s, KeyEventArgs e) { if (e.Key == Key.Enter) AlCanjear(s, e); }

        private async void AlCanjear(object s, RoutedEventArgs e)
        {
            if (_ocupada) return;
            Ocupar("Canjeando…");
            var (ok, texto) = await Licencia.Canjear(codigo.Text);
            if (ok) codigo.Text = "";
            Soltar(texto, ok ? "Ok" : "Aviso");
        }

        private async void AlCrearCodigos(object s, RoutedEventArgs e)
        {
            if (_ocupada) return;
            Ocupar("Creando códigos…");
            var (nuevos, texto) = await Licencia.CrearCodigos(5);
            if (nuevos.Count > 0) { _creados = nuevos; texto = ""; }
            Soltar(texto, "Aviso");
        }

        private void AlCopiar(object s, RoutedEventArgs e)
        {
            // Otro programa puede tener ocupado el portapapeles en ese momento
            try { Clipboard.SetDataObject(string.Join("\r\n", _creados), true); Soltar("Copiados.", "Ok"); }
            catch (Exception) { Soltar("No se han podido copiar. Prueba otra vez.", "Aviso"); }
        }

        private void AlSalir(object s, RoutedEventArgs e)
        {
            _creados.Clear();
            codigo.Text = "";
            _motor.Salir();
            Mostrar();
        }

        private void Ocupar(string texto)
        {
            _ocupada = true;
            mensaje.Foreground = (Brush)FindResource("TextoSuave");
            mensaje.Text = texto;
            Pintar();
        }

        private void Soltar(string texto, string color)
        {
            _ocupada = false;
            mensaje.Foreground = (Brush)FindResource(color);
            mensaje.Text = texto;
            _motor.Repintar();
        }
    }
}
