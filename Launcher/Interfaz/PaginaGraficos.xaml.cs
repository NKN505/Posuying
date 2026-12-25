using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Posuying.Launcher
{
    // GRAFICOS: dejarlos puestos antes de abrir el juego. Son las mismas opciones de dentro
    // (ver Graficos): lo que se cambia aqui sale alli, y al reves. Se guarda al momento.
    public partial class PaginaGraficos : Grid, IPagina
    {
        private static readonly int[] Escalas = { 50, 60, 70, 80, 90, 100 };

        private readonly Motor _motor;
        private readonly RadioButton[] _casillas;
        private bool _poniendo;

        public PaginaGraficos(Motor motor)
        {
            _motor = motor;
            InitializeComponent();
            _casillas = Graficos.Perfiles.Select((p, i) =>
            {
                var c = new RadioButton { Content = p.nombre.ToUpper(), Style = (Style)FindResource("Casilla"), Margin = new Thickness(3, 0, 3, 0) };
                c.Click += (s, e) => { Graficos.Poner(Graficos.Perfiles[i]); Guardar(); Rellenar(); };
                casillas.Children.Add(c);
                return c;
            }).ToArray();

            resolucion.Cambiado += () => { var r = Graficos.Resoluciones[resolucion.Indice]; Graficos.Ancho = r.ancho; Graficos.Alto = r.alto; Guardar(); };
            pantalla.Cambiado += () => { Graficos.Completa = pantalla.Indice == 0; Guardar(); };
            fps.Cambiado += () => { Graficos.LimiteFps = Graficos.Fps[fps.Indice]; Guardar(); };
            bruma.Cambiado += () => { Graficos.Bruma = bruma.Indice; Guardar(); PintarPerfil(); };
            escala.Cambiado += () => { Graficos.Escala = Escalas[escala.Indice] / 100f; Guardar(); PintarPerfil(); };
        }

        public void Mostrar()
        {
            Graficos.Leer();
            Rellenar();
            var (tarjeta, memoria) = Graficos.Tarjeta();
            consejo.Text = tarjeta == null ? "" : "Recomendado para tu " + tarjeta + ": " + Graficos.Perfiles[Graficos.Recomendado(memoria)].nombre + ".";
        }

        public void Pintar()
        {
            todo.IsEnabled = !_motor.Jugando;
            todo.Opacity = _motor.Jugando ? 0.45 : 1;
            pie.Text = _motor.Jugando ? "Con el juego abierto se cambian dentro, en Opciones."
                                      : "Se guarda solo. El resto de opciones está dentro del juego.";
        }

        private void Rellenar()
        {
            _poniendo = true;
            var lista = Graficos.Resoluciones;
            int r = lista.FindIndex(x => x.ancho == Graficos.Ancho && x.alto == Graficos.Alto);
            if (r < 0) { lista.Add((Graficos.Ancho, Graficos.Alto)); r = lista.Count - 1; }   // una escrita a mano
            resolucion.Poner(lista.Select(x => x.ancho + " × " + x.alto).ToList(), r);
            pantalla.Poner(new[] { "Completa", "En ventana" }, Graficos.Completa ? 0 : 1);
            fps.Poner(Graficos.Fps.Select(Graficos.TextoFps).ToList(), Math.Max(0, Array.IndexOf(Graficos.Fps, Graficos.LimiteFps)));
            bruma.Poner(Graficos.Brumas, Graficos.Bruma);
            int cerca = Enumerable.Range(0, Escalas.Length).OrderBy(i => Math.Abs(Escalas[i] - Graficos.Escala * 100)).First();
            escala.Poner(Escalas.Select(e => e + " %").ToList(), cerca);
            PintarPerfil();
            _poniendo = false;
        }

        private void PintarPerfil()
        {
            int actual = Graficos.PerfilActual;
            for (int i = 0; i < _casillas.Length; i++) _casillas[i].IsChecked = i == actual;
        }

        private void Guardar()
        {
            if (_poniendo || Juego.Abierto) return;
            try { Graficos.Guardar(); }
            catch (Exception e) { Registro.Apuntar("No se han podido guardar los graficos: " + e.Message); pie.Text = "No se han podido guardar."; }
        }
    }
}
