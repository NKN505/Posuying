#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Posuying.Launcher
{
    // Solo en la version de pruebas. Con -fuera la ventana se abre fuera de la pantalla y se
    // maneja desde un script (los botones, por accesibilidad de Windows). Para fotografiarla:
    // escribir la ruta de la imagen en <carpeta de datos>\foto.txt. Con -vivo el fondo se mueve
    // aunque no se este mirando, para medir lo que gasta.
    public static class Pruebas
    {
        public static void Preparar(Ventana v, string[] args)
        {
            if (!args.Contains("-fuera")) return;
            v.WindowStartupLocation = WindowStartupLocation.Manual;
            v.Left = -6000;
            v.Top = 100;
            v.ShowActivated = false;
            v.ShowInTaskbar = false;

            string pedido = Path.Combine(Rutas.Datos, "foto.txt");
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            bool vivo = args.Contains("-vivo");
            reloj.Tick += (s, e) =>
            {
                if (vivo) v.fondo.Vivo = true;
                if (!File.Exists(pedido)) return;
                string destino = File.ReadAllText(pedido).Trim();
                if (destino == "") return;
                File.Delete(pedido);
                Fotografiar((FrameworkElement)v.Content, destino);
            };
            reloj.Start();
        }

        private static void Fotografiar(FrameworkElement que, string destino)
        {
            const double k = 1.25;
            var b = new RenderTargetBitmap((int)(que.ActualWidth * k), (int)(que.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            b.Render(que);
            var c = new PngBitmapEncoder { Frames = { BitmapFrame.Create(b) } };
            using (var f = File.Create(destino + ".tmp")) c.Save(f);
            File.Move(destino + ".tmp", destino);
        }
    }
}
#endif
