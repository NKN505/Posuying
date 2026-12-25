using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Controls;

namespace Posuying.Launcher
{
    // INICIO: que trae la ultima version. El texto se escribe al publicarla.
    public partial class PaginaInicio : Grid, IPagina
    {
        private readonly Motor _motor;
        private Manifiesto _pintado;

        public PaginaInicio(Motor motor)
        {
            _motor = motor;
            InitializeComponent();
        }

        public void Mostrar() { }

        public void Pintar()
        {
            var m = _motor.Conocida;
            if (m == null)
            {
                cual.Text = _motor.Buscando ? "Buscando novedades…" : _motor.NadaPublicado ? "Todavía no hay ninguna versión publicada." : "Sin conexión.";
                lista.ItemsSource = null;
                return;
            }
            if (m == _pintado) return;
            _pintado = m;
            cual.Text = "Versión " + m.version + (DateTime.TryParseExact(m.fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? "   ·   " + d.ToString("d 'de' MMMM", new CultureInfo("es-ES")) : "");
            lista.ItemsSource = m.novedades != null && m.novedades.Count > 0 ? m.novedades : new List<string> { "Arreglos y mejoras." };
        }
    }
}
