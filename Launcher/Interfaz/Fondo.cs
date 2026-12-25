using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Posuying.Launcher
{
    // El fondo vivo: la calle (Recursos/fondo.jpg, una captura del juego) se acerca muy
    // despacio, la farola tiembla y pasan dos capas de bruma.
    //
    // Gasta poco a proposito: todo va con un mismo reloj a 24 imagenes por segundo (con uno
    // por cosa, cada uno repinta cuando le toca y acaban siendo 60), y lo transparente lo es
    // en el pincel, no en el elemento, que obligaria a pintarlo aparte. Y se para del todo
    // cuando nadie lo mira (Vivo = false): con el juego abierto no tiene que gastar nada.
    public class Fondo : Grid
    {
        private const int Imagenes = 24;
        private readonly ParallelTimeline _todo = new ParallelTimeline { RepeatBehavior = RepeatBehavior.Forever };
        private readonly List<(IAnimatable que, DependencyProperty propiedad)> _movidos = new List<(IAnimatable, DependencyProperty)>();
        private readonly ClockController _reloj;
        private bool _vivo = true;

        public Fondo()
        {
            ClipToBounds = true;
            Background = Brushes.Black;

            // La imagen, ya reducida al tamano al que se va a ver: moverla sale casi gratis
            var foto = new BitmapImage();
            foto.BeginInit();
            foto.UriSource = new Uri("pack://application:,,,/Recursos/fondo.jpg");
            foto.CacheOption = BitmapCacheOption.OnLoad;
            foto.EndInit();
            foto.Freeze();
            var imagen = new Image { Source = foto, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(imagen, BitmapScalingMode.LowQuality);

            // El resplandor de la farola, en su sitio de la imagen
            var luz = new System.Windows.Shapes.Rectangle
            {
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.489, 0.305), GradientOrigin = new Point(0.489, 0.305), RadiusX = 0.3, RadiusY = 0.5,
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(150, 255, 205, 140), 0),
                        new GradientStop(Color.FromArgb(48, 225, 160, 100), 0.28),
                        new GradientStop(Color.FromArgb(0, 200, 130, 80), 1),
                    }
                }
            };

            var zoom = new ScaleTransform(1.03, 1.03);
            var mover = new TranslateTransform();
            var escena = new Grid { RenderTransformOrigin = new Point(0.45, 0.5), RenderTransform = new TransformGroup { Children = { zoom, mover } } };
            escena.Children.Add(imagen);
            escena.Children.Add(luz);
            Children.Add(escena);

            Mover(zoom, ScaleTransform.ScaleXProperty, 1.03, 1.11, 38, true);
            Mover(zoom, ScaleTransform.ScaleYProperty, 1.03, 1.11, 38, true);
            Mover(mover, TranslateTransform.XProperty, -7, 7, 27, true);
            Temblar(luz.Fill);

            // La de atras, mas grande y lenta; la de delante, a ras de suelo
            Niebla(3, 1500, 640, 0.30, 0.30, 110);
            Niebla(11, 2100, 520, 0.60, 0.42, 74);

            Timeline.SetDesiredFrameRate(_todo, Imagenes);
            var reloj = _todo.CreateClock();
            for (int i = 0; i < _movidos.Count; i++) _movidos[i].que.ApplyAnimationClock(_movidos[i].propiedad, (AnimationClock)reloj.Children[i]);
            _reloj = reloj.Controller;
        }

        // ---------- Movimiento ----------

        private void Anadir(IAnimatable que, DependencyProperty propiedad, AnimationTimeline como)
        {
            _todo.Children.Add(como);
            _movidos.Add((que, propiedad));
        }

        private void Mover(Animatable que, DependencyProperty propiedad, double de, double a, double segundos, bool vuelve)
        {
            var m = new DoubleAnimation(de, a, TimeSpan.FromSeconds(segundos)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = vuelve };
            if (vuelve) m.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Anadir(que, propiedad, m);
        }

        // Bombilla vieja: casi siempre estable, con algun bajon
        private void Temblar(Brush luz)
        {
            var m = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(11), RepeatBehavior = RepeatBehavior.Forever };
            double[] pasos = { 0, 0.5, 1.8, 0.62, 3.1, 0.5, 4.0, 0.5, 4.06, 0.12, 4.14, 0.46, 4.2, 0.2, 4.34, 0.56, 6.4, 0.48, 8.2, 0.6, 9.0, 0.52, 9.05, 0.26, 9.16, 0.5, 11, 0.5 };
            for (int i = 0; i < pasos.Length; i += 2)
                m.KeyFrames.Add(new LinearDoubleKeyFrame(pasos[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(pasos[i]))));
            Anadir(luz, Brush.OpacityProperty, m);
        }

        /// <summary>Se mueve. Parado no gasta nada.</summary>
        public bool Vivo
        {
            get => _vivo;
            set
            {
                if (_vivo == value) return;
                _vivo = value;
                if (value) _reloj.Resume(); else _reloj.Pause();
            }
        }

        // ---------- Bruma ----------

        private void Niebla(int semilla, double ancho, double alto, double desde, double fuerza, double segundos)
        {
            var paso = new TranslateTransform();
            Children.Add(new System.Windows.Shapes.Rectangle
            {
                Height = alto, VerticalAlignment = VerticalAlignment.Bottom,
                Fill = new ImageBrush(Nube(semilla, desde))
                {
                    Opacity = fuerza, TileMode = TileMode.Tile, Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute,
                    Viewport = new Rect(0, 0, ancho, alto), Transform = paso
                }
            });
            Mover(paso, TranslateTransform.XProperty, 0, ancho, segundos, false);
        }

        // Ruido suave que casa por los lados, para que al pasar no se vea la costura
        private static BitmapSource Nube(int semilla, double desde)
        {
            const int w = 384, h = 160;
            var azar = new Random(semilla);
            var suma = new double[w * h];
            double peso = 1, total = 0;
            for (int celdas = 3; celdas <= 24; celdas *= 2, peso *= 0.55)
            {
                int filas = Math.Max(2, celdas / 2);
                var r = new double[celdas * (filas + 1)];
                for (int i = 0; i < r.Length; i++) r[i] = azar.NextDouble();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double u = x * celdas / (double)w, v = y * filas / (double)h;
                        int x0 = (int)u, y0 = (int)v, x1 = (x0 + 1) % celdas, y1 = Math.Min(filas, y0 + 1);
                        u -= x0; v -= y0;
                        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
                        double a = r[y0 * celdas + x0] * (1 - u) + r[y0 * celdas + x1] * u;
                        double b = r[y1 * celdas + x0] * (1 - u) + r[y1 * celdas + x1] * u;
                        suma[y * w + x] += (a * (1 - v) + b * v) * peso;
                    }
                total += peso;
            }

            var p = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                // Se deshace hacia arriba y un poco en el borde de abajo
                double alto = Math.Min(1, y / (h * (1 - desde))) * Math.Min(1, (h - y) / (h * 0.12));
                for (int x = 0; x < w; x++)
                {
                    double n = Math.Max(0, Math.Min(1, (suma[y * w + x] / total - 0.34) / 0.4));
                    double a = n * n * (3 - 2 * n) * alto;
                    int i = (y * w + x) * 4;
                    p[i] = (byte)(140 * a); p[i + 1] = (byte)(158 * a); p[i + 2] = (byte)(178 * a); p[i + 3] = (byte)(255 * a);
                }
            }
            var nube = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, p, w * 4);
            nube.Freeze();
            return nube;
        }
    }
}
