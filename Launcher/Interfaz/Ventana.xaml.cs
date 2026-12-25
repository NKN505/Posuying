using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Posuying.Launcher
{
    // La ventana. Pinta lo que dice el Motor (Pintar) y le pasa lo que pulsa el jugador.
    // Cada seccion de la izquierda es una Pagina.
    public partial class Ventana : Window
    {
        private static readonly string[] Titulos = { "NOVEDADES", "CUENTA", "GRÁFICOS", "INSTALACIÓN" };

        private readonly Motor _motor;
        private readonly bool _preguntarDesinstalar;
        private readonly IPagina[] _paginas;
        private readonly DispatcherTimer _repaso = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private int _pagina = -1;
        private bool _cerrar;

        public Motor Motor => _motor;

        public Ventana(Motor motor, bool preguntarDesinstalar)
        {
            _motor = motor;
            _preguntarDesinstalar = preguntarDesinstalar;
            InitializeComponent();
            Caber();

            _paginas = new IPagina[] { new PaginaInicio(motor), new PaginaCuenta(motor), new PaginaGraficos(motor), new PaginaInstalacion(motor, this) };
            foreach (UIElement p in _paginas) { p.Visibility = Visibility.Collapsed; hueco.Children.Add(p); }
            navInicio.IsChecked = true;

            motor.Cambio += Pintar;
            motor.JuegoAbierto += AlAbrirse;
            motor.JuegoCerrado += AlCerrarse;
            motor.LauncherRenovado += () => { _cerrar = true; Programa.Reiniciar(); };
            _repaso.Tick += (s, e) => motor.Repasar();
            Activated += (s, e) => Vida();
            Deactivated += (s, e) => Vida();
            StateChanged += (s, e) => Vida();
            IsVisibleChanged += (s, e) => Vida();
            SourceInitialized += (s, e) => Redondear();
            Loaded += async (s, e) =>
            {
                Entrada();
                _repaso.Start();
                var arranque = motor.Arrancar();
                if (_preguntarDesinstalar) { Ir(3); await Desinstalar(); }
                await arranque;
            };
            Pintar();
        }

        // ---------- Pintar ----------

        private void Pintar()
        {
            var a = _motor.Principal;
            bool yaEsta = a == Accion.IniciarSesion && _pagina == 1;   // el formulario ya esta delante
            principal.Content = yaEsta ? "JUGAR" : TextoDe(a);
            principal.IsEnabled = !yaEsta && a != Accion.Esperar && a != Accion.Abriendo && a != Accion.Jugando;
            principal.Style = (Style)FindResource(a == Accion.Parar ? "BotonParar" : "BotonPrincipal");
            segundo.Visibility = _motor.PuedeJugarSinActualizar ? Visibility.Visible : Visibility.Collapsed;

            Estado(out string que, out string mas, out string color);
            estado.Text = que;
            detalle.Text = mas;
            detalle.Foreground = (Brush)FindResource(color);
            PintarBarra();
            PintarChapa();
            if (_pagina >= 0) _paginas[_pagina].Pintar();
        }

        private string TextoDe(Accion a)
        {
            switch (a)
            {
                case Accion.Reintentar: return "REINTENTAR";
                case Accion.Instalar: return "INSTALAR";
                case Accion.Terminar: return _motor.CopiaSuelta ? "ACTUALIZAR" : "TERMINAR";
                case Accion.Reparar: return "REPARAR";
                case Accion.IniciarSesion: return "INICIAR SESIÓN";
                case Accion.Actualizar: return "ACTUALIZAR";
                case Accion.Jugar: return "JUGAR";
                case Accion.Abriendo: return "ABRIENDO…";
                case Accion.Jugando: return "JUGANDO";
                case Accion.Parar: return "PARAR";
                default: return _motor.Trabajando && _motor.Avance.paso == Paso.Instalando ? "INSTALANDO…" : "UN MOMENTO…";
            }
        }

        // Las dos lineas de abajo a la izquierda
        private void Estado(out string que, out string mas, out string color)
        {
            var m = _motor;
            color = "TextoSuave";
            que = m.Instalada != null ? "VERSIÓN " + m.Instalada : m.Publicada != null ? "VERSIÓN " + m.Publicada.version : "";

            if (m.Trabajando)
            {
                var v = m.Avance;
                switch (v.paso)
                {
                    case Paso.Comprobando: que = "COMPROBANDO LOS ARCHIVOS"; mas = Porcentaje(v); return;
                    case Paso.Instalando: que = "INSTALANDO"; mas = "Un momento, casi está."; return;
                    case Paso.Moviendo: que = "MOVIENDO EL JUEGO"; mas = Marcha(v); return;
                    case Paso.Borrando: que = "BORRANDO LA COPIA DE ANTES"; mas = "Un momento, casi está."; return;
                }
                que = "DESCARGANDO LA VERSIÓN " + m.Publicada.version;
                mas = Marcha(v);
                return;
            }
            if (m.DiscoQueFalta != null) { que = "FALTA EL DISCO " + m.DiscoQueFalta; mas = "El juego está ahí. Conéctalo, o elige otra carpeta en Instalación."; color = "Aviso"; return; }
            if (m.Problema != null) { mas = m.Problema; color = "Aviso"; return; }
            if (m.Nota != null) { mas = m.Nota; return; }
            if (m.Jugando) { mas = "El juego está abierto."; return; }
            if (m.Abriendo) { mas = "Abriendo el juego…"; return; }
            if (m.Buscando) { mas = "Buscando novedades…"; return; }
            if (m.Perdido) { que = "EL JUEGO NO ESTÁ EN SU CARPETA"; mas = "Si lo has movido, dinos dónde está en Instalación." + (m.Publicada != null ? " Si no, son " + Versiones.Tamano(m.PorBajar) + " de descarga." : ""); color = "Aviso"; return; }
            if (!m.HayJuego) { mas = m.Publicada != null ? "Descarga de " + Versiones.Tamano(m.PorBajar) : m.NadaPublicado ? "Todavía no hay ninguna versión publicada." : ""; return; }
            if (m.Instalada == null || !Instalacion.Hecha)
            {
                que = m.CopiaSuelta || !Instalacion.Hecha ? "YA TIENES EL JUEGO" : "INSTALACIÓN A MEDIAS";
                mas = m.Publicada == null ? "Hace falta conexión para comprobarlo." : m.Pendientes < 0 ? "Falta comprobar si está al día." : m.PorBajar > 0 ? "Solo hay que descargar " + Versiones.Tamano(m.PorBajar) + "." : "No hay que descargar nada.";
                return;
            }
            if (m.Pendientes > 0 && m.Publicada.version == m.Instalada) { que = "FALTAN ARCHIVOS DEL JUEGO"; mas = "Descarga de " + Versiones.Tamano(m.PorBajar); color = "Aviso"; return; }
            if (m.Pendientes > 0) { que = "VERSIÓN " + m.Publicada.version + " DISPONIBLE"; mas = "Descarga de " + Versiones.Tamano(m.PorBajar) + "   ·   tienes la " + m.Instalada; return; }
            mas = Cuenta.Conectada || Cuenta.Recordada || m.CuentaPendiente ? "Todo al día." : "Inicia sesión para jugar.";
        }

        private static string Marcha(Avance v) => v.total <= 0 ? "" :
            Megas(v.hecho, v.total) + (v.porSegundo > 0 ? "   ·   " + (v.porSegundo / (1 << 20)).ToString("0.0") + " MB/s   ·   " + Queda((v.total - v.hecho) / v.porSegundo) : "");
        private static string Porcentaje(Avance v) => v.total > 0 ? (100 * v.hecho / v.total) + " %" : "";
        private static string Megas(long hecho, long total) => (hecho >> 20) + " de " + Math.Max(1, total >> 20) + " MB";
        private static string Queda(double s) => s < 5 ? "ya casi" : s < 90 ? "quedan " + (int)s + " s" : "quedan " + (int)Math.Round(s / 60) + " min";

        private void PintarBarra()
        {
            bool ver = _motor.Trabajando;
            var v = _motor.Avance;
            double k = ver && v.total > 0 ? Math.Min(1, v.hecho / (double)v.total) : 0;
            barra.Visibility = ver ? Visibility.Visible : Visibility.Collapsed;
            barraEscala.ScaleX = k;
            TaskbarItemInfo.ProgressState = !ver ? TaskbarItemProgressState.None : v.total > 0 ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.Indeterminate;
            TaskbarItemInfo.ProgressValue = k;
        }

        private void PintarChapa()
        {
            string color = "TextoTenue", texto;
            if (_motor.CuentaPendiente) texto = "Entrando…";
            else if (Cuenta.Recordada) texto = Cuenta.Usuario + "  ·  sin conexión";
            else if (!Cuenta.Conectada) texto = "Sin sesión";
            else
            {
                texto = Cuenta.Usuario;
                color = "Ok";
                if (Licencia.Comprobada) texto += Licencia.Tiene ? "  ·  Versión completa" : "  ·  Sin licencia";
                if (Licencia.Comprobada && !Licencia.Tiene) color = "Aviso";
            }
            chapaTexto.Text = texto;
            chapa.Tag = FindResource(color);
        }

        // ---------- Navegar ----------

        public void Ir(int pagina) => ((RadioButton)nav.Children[pagina]).IsChecked = true;

        private void AlNavegar(object s, RoutedEventArgs e)
        {
            if (_paginas == null) return;
            int nueva = int.Parse((string)((RadioButton)s).Tag);
            if (nueva == _pagina) return;
            if (_pagina >= 0) ((UIElement)_paginas[_pagina]).Visibility = Visibility.Collapsed;
            _pagina = nueva;
            titulo.Text = Titulos[nueva];
            var p = (UIElement)_paginas[nueva];
            p.Visibility = Visibility.Visible;
            _paginas[nueva].Mostrar();
            Pintar();
            // Entra con un fundido corto, desplazandose un poco
            Mover(p, OpacityProperty, 0, 1, 0.22);
            var t = new TranslateTransform();
            p.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.XProperty, Suave(14, 0, 0.26));
        }

        private void AlPulsarChapa(object s, RoutedEventArgs e) => Ir(1);

        private async void AlPulsarPrincipal(object s, RoutedEventArgs e)
        {
            switch (_motor.Principal)
            {
                case Accion.Reintentar: await _motor.Buscar(); break;
                case Accion.Instalar:
                    if (Instalacion.Hecha) await _motor.Poner(false);
                    else await _motor.Instalar(((PaginaInstalacion)_paginas[3]).AccesoEscritorio);
                    break;
                case Accion.Terminar:
                case Accion.Reparar:
                case Accion.Actualizar: await _motor.Poner(false); break;
                case Accion.IniciarSesion: Ir(1); break;
                case Accion.Jugar: await _motor.Jugar(); break;
                case Accion.Parar: _motor.Parar(); break;
            }
        }

        private async void AlPulsarSegundo(object s, RoutedEventArgs e) => await _motor.Jugar();

        // ---------- El juego se abre y se cierra ----------

        private void AlAbrirse()
        {
            Responder(false);
            Hide();
        }

        private async void AlCerrarse(bool bien)
        {
            Mostrar();
            _paginas[_pagina].Mostrar();   // en el juego se pueden haber cambiado los graficos
            if (!bien && await Preguntar("El juego se ha cerrado de golpe", "Si vuelve a pasar, mándanos el registro: el archivo Player.log de esa carpeta. También puedes probar «Verificar archivos» en Instalación.", "VER EL REGISTRO", "CERRAR"))
                Abrir(Juego.CarpetaRegistro);
        }

        public void Mostrar()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        public static void Abrir(string carpeta)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + carpeta + "\""); }
            catch (Exception e) { Registro.Apuntar(e.Message); }
        }

        // ---------- Preguntas ----------

        private TaskCompletionSource<bool> _respuesta;

        public Task<bool> Preguntar(string titulo, string texto, string si, string no)
        {
            Responder(false);   // la que hubiera a medias
            preguntaTitulo.Text = titulo;
            preguntaTexto.Text = texto;
            preguntaSi.Content = si;
            preguntaNo.Content = no ?? si;
            preguntaSi.Visibility = no == null ? Visibility.Collapsed : Visibility.Visible;   // solo un aviso
            velo.Visibility = Visibility.Visible;
            Mover(velo, OpacityProperty, 0, 1, 0.15);
            preguntaNo.Focus();
            _respuesta = new TaskCompletionSource<bool>();
            return _respuesta.Task;
        }

        public Task Decir(string titulo, string texto) => Preguntar(titulo, texto, "VALE", null);

        private void AlResponder(object s, RoutedEventArgs e) => Responder(s == preguntaSi);

        private void Responder(bool si)
        {
            velo.Visibility = Visibility.Collapsed;
            var r = _respuesta;
            _respuesta = null;
            r?.TrySetResult(si);
        }

        public async Task Desinstalar()
        {
            if (!await Preguntar("¿Desinstalar Posuying?", (_motor.DiscoQueFalta == null
                ? "Se borran el juego (" + Instalacion.Juego + ") y el launcher."
                : "Se borra el launcher. El juego está en el disco " + _motor.DiscoQueFalta + ", que no está conectado, así que se queda ahí.") + " Tu cuenta, tu licencia y tus ajustes no se pierden.", "DESINSTALAR", "CANCELAR")) return;
            if (Juego.Abierto) { await Decir("El juego está abierto", "Ciérralo antes de desinstalar."); return; }
            try { await Task.Run(() => Instalacion.Desinstalar()); }
            catch (Fallo f) { await Decir("No se ha podido desinstalar", f.Message); return; }
            _cerrar = true;
            Close();
        }

        // ---------- Ventana ----------

        // En una pantalla pequena, todo mas pequeno
        private void Caber()
        {
            var sitio = SystemParameters.WorkArea;
            double k = Math.Min(1, Math.Min(sitio.Width * 0.97 / Width, sitio.Height * 0.97 / Height));
            raiz.LayoutTransform = new ScaleTransform(k, k);
            Width *= k;
            Height *= k;
        }

        // El fondo solo se mueve si se esta mirando
        private void Vida() => fondo.Vivo = IsVisible && IsActive && WindowState != WindowState.Minimized;

        private void Entrada()
        {
            Mover(raiz, OpacityProperty, 0, 1, 0.45);
            var t = new TranslateTransform();
            panel.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.XProperty, Suave(40, 0, 0.6));
        }

        private static void Mover(UIElement que, DependencyProperty propiedad, double de, double a, double segundos) => que.BeginAnimation(propiedad, Suave(de, a, segundos));

        private static DoubleAnimation Suave(double de, double a, double segundos) =>
            new DoubleAnimation(de, a, TimeSpan.FromSeconds(segundos)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

        private void AlMinimizar(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void AlCerrar(object s, RoutedEventArgs e) => Close();

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && velo.Visibility == Visibility.Visible) { Responder(false); e.Handled = true; }
            base.OnPreviewKeyDown(e);
        }

        protected override async void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_cerrar || !_motor.Trabajando) return;
            e.Cancel = true;
            if (!_motor.SePuedeParar) return;   // son unos segundos: a medias quedaria roto
            bool moviendo = _motor.Avance.paso == Paso.Moviendo;
            if (!await (moviendo ? Preguntar("Se está moviendo el juego", "Si sales ahora, se queda en la carpeta de antes.", "SALIR", "SEGUIR MOVIENDO")
                                 : Preguntar("Se está descargando el juego", "Si sales ahora, la próxima vez sigue donde estaba.", "SALIR", "SEGUIR DESCARGANDO"))) return;
            if (_motor.Trabajando && !_motor.SePuedeParar) return;
            _motor.Parar();
            for (int i = 0; i < 200 && _motor.Trabajando; i++) await Task.Delay(50);   // que cierre archivos y deshaga lo copiado
            _cerrar = true;
            Close();
        }

        // Esquinas redondeadas de Windows 11 (en Windows 10 no hace nada)
        private void Redondear()
        {
            int redondas = 2;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref redondas, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr ventana, int cual, ref int valor, int tamano);
    }

    /// <summary>Una seccion de la ventana.</summary>
    public interface IPagina
    {
        /// <summary>Se acaba de abrir: leer lo que haga falta.</summary>
        void Mostrar();
        /// <summary>Ha cambiado algo en el Motor.</summary>
        void Pintar();
    }
}
