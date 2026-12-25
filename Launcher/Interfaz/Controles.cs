using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Posuying.Launcher
{
    /// <summary>Un boton que cambia de color poco a poco al pasar por encima.</summary>
    public class Boton : Button
    {
        public static readonly DependencyProperty EncimaProperty = DependencyProperty.Register("Encima", typeof(Brush), typeof(Boton));
        /// <summary>El fondo con el raton encima.</summary>
        public Brush Encima { get => (Brush)GetValue(EncimaProperty); set => SetValue(EncimaProperty, value); }
    }

    // Una opcion con flechas: "Bruma    ‹ Media ›". Como en las opciones del juego. Tambien
    // con las flechas del teclado.
    public class Selector : Grid
    {
        public event Action Cambiado;

        private readonly TextBlock _nombre = new TextBlock(), _valor = new TextBlock();
        private readonly Boton _menos, _mas;
        private IList<string> _opciones = new string[0];
        private int _indice;

        public string Nombre { get => _nombre.Text; set { _nombre.Text = value; AutomationProperties.SetName(this, value); } }
        public int Indice => _indice;

        public Selector()
        {
            Height = 34;
            Focusable = true;
            FocusVisualStyle = (Style)Application.Current.FindResource("Foco");
            ColumnDefinitions.Add(new ColumnDefinition());
            foreach (double ancho in new[] { 30.0, 138.0, 30.0 }) ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ancho) });

            _nombre.Style = (Style)Application.Current.FindResource("TextoNormal");
            _nombre.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(_nombre);
            _menos = Flecha("‹", -1, 1);
            _mas = Flecha("›", 1, 3);
            _valor.Style = (Style)Application.Current.FindResource("TextoNormal");
            _valor.Foreground = (Brush)Application.Current.FindResource("Texto");
            _valor.HorizontalAlignment = HorizontalAlignment.Center;
            _valor.VerticalAlignment = VerticalAlignment.Center;
            SetColumn(_valor, 2);
            Children.Add(_valor);
        }

        private Boton Flecha(string texto, int paso, int columna)
        {
            var b = new Boton { Content = texto, Style = (Style)Application.Current.FindResource("Flecha"), Focusable = false };
            AutomationProperties.SetName(b, paso < 0 ? "Anterior" : "Siguiente");
            b.Click += (s, e) => { Focus(); Mover(paso); };
            SetColumn(b, columna);
            Children.Add(b);
            return b;
        }

        public void Poner(IList<string> opciones, int indice)
        {
            _opciones = opciones;
            _indice = Math.Max(0, Math.Min(opciones.Count - 1, indice));
            Pintar();
        }

        private void Mover(int paso)
        {
            int i = _indice + paso;
            if (i < 0 || i >= _opciones.Count) return;
            _indice = i;
            Pintar();
            Cambiado?.Invoke();
        }

        private void Pintar()
        {
            _valor.Text = _opciones.Count > 0 ? _opciones[_indice] : "";
            _menos.IsEnabled = _indice > 0;
            _mas.IsEnabled = _indice < _opciones.Count - 1;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Left || e.Key == Key.Right) { Mover(e.Key == Key.Left ? -1 : 1); e.Handled = true; }
            base.OnKeyDown(e);
        }
    }
}
