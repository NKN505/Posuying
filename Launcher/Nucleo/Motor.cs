using System;
using System.Threading;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    /// <summary>Lo que hace ahora mismo el boton grande.</summary>
    public enum Accion { Esperar, Reintentar, Instalar, Terminar, IniciarSesion, Reparar, Actualizar, Jugar, Abriendo, Jugando, Parar }

    // Que esta pasando: que version hay publicada, si se esta descargando, que cuenta hay y si
    // el juego esta abierto. La ventana solo lo pinta: cada vez que algo cambia, salta Cambio.
    //
    // Todo corre en el hilo de la ventana. Lo lento (descargar, comprobar) va aparte y vuelve aqui.
    public class Motor
    {
        /// <summary>Algo ha cambiado: hay que volver a pintar.</summary>
        public event Action Cambio;
        /// <summary>Lo acabamos de abrir nosotros y ya se ve.</summary>
        public event Action JuegoAbierto;
        /// <summary>El juego se ha cerrado. True si se ha cerrado bien.</summary>
        public event Action<bool> JuegoCerrado;
        /// <summary>Se ha puesto un launcher nuevo: hay que volver a arrancar.</summary>
        public event Action LauncherRenovado;

        // ---------- Estado ----------

        /// <summary>La ultima version publicada (null si no se sabe o no hay ninguna).</summary>
        public Manifiesto Publicada { get; private set; }
        /// <summary>Lo ultimo que se supo, aunque ahora no haya conexion. Solo para ensenar las novedades.</summary>
        public Manifiesto Conocida { get; private set; }
        public bool NadaPublicado { get; private set; }
        public bool Buscando { get; private set; }

        public bool HayJuego { get; private set; }
        /// <summary>Version instalada, o null si no hay o se quedo a medias.</summary>
        public string Instalada { get; private set; }
        /// <summary>Archivos que faltan o han cambiado para estar al dia (-1 si no se sabe), y cuanto hay que bajar.</summary>
        public int Pendientes { get; private set; } = -1;
        public long PorBajar { get; private set; }
        /// <summary>El juego esta en un disco que no esta conectado: "E:". Null si no falta nada.</summary>
        public string DiscoQueFalta { get; private set; }
        /// <summary>El jugador ha senalado una copia que ya tenia, y aun no se ha puesto al dia.</summary>
        public bool CopiaSuelta { get; private set; }
        /// <summary>Estaba instalado, pero ya no esta en su carpeta.</summary>
        public bool Perdido => Instalacion.Hecha && !HayJuego && DiscoQueFalta == null && Instalacion.Ultima != null;

        public bool Trabajando => _parar != null;
        public Avance Avance { get; private set; }

        public bool CuentaPendiente { get; private set; } = true;
        public bool ComprobandoLicencia => _comprobando != null;
        public string ErrorLicencia { get; private set; }

        public bool Abriendo { get; private set; }
        public bool Jugando { get; private set; }

        /// <summary>Lo ultimo que ha ido mal, para ensenarlo junto al boton.</summary>
        public string Problema { get; private set; }
        /// <summary>Un aviso que no es un error.</summary>
        public string Nota { get; private set; }

        private CancellationTokenSource _parar;
        private Task _comprobando;
        private DateTime _buscadoEn;
        private int _cambios;   // cuantas veces ha cambiado lo instalado: lo que se calculo antes ya no vale
        private bool _repasando;
        private readonly bool _recienRenovado;

        /// <param name="recienRenovado">Acaba de cambiarse por uno nuevo: que no vuelva a hacerlo.</param>
        public Motor(bool recienRenovado) => _recienRenovado = recienRenovado;

        private void Avisar() => Cambio?.Invoke();
        /// <summary>Lo pide una pagina que ha cambiado algo por su cuenta.</summary>
        public void Repintar() => Avisar();

        /// <summary>Que toca hacer, por orden de lo que hace falta primero.</summary>
        public Accion Principal
        {
            get
            {
                if (Jugando) return Accion.Jugando;
                if (Abriendo) return Accion.Abriendo;
                if (Trabajando) return SePuedeParar ? Accion.Parar : Accion.Esperar;
                if (DiscoQueFalta != null) return Accion.Reintentar;
                if (!Instalacion.Hecha || !HayJuego || Instalada == null)
                {
                    if (Publicada != null) return Instalacion.Hecha && HayJuego ? Accion.Terminar : Accion.Instalar;
                    return Buscando ? Accion.Esperar : Accion.Reintentar;
                }
                if (CuentaPendiente) return Accion.Esperar;
                if (!Cuenta.Conectada && !Cuenta.Recordada) return Accion.IniciarSesion;
                // Sin licencia tambien se juega: que incluye cada version lo decide el juego
                return Pendientes <= 0 || Publicada == null ? Accion.Jugar : Publicada.version == Instalada ? Accion.Reparar : Accion.Actualizar;
            }
        }

        /// <summary>Lo que se esta haciendo se puede dejar a medias sin romper nada.</summary>
        public bool SePuedeParar => Trabajando && Avance.paso != Paso.Instalando && Avance.paso != Paso.Borrando;

        /// <summary>Hay version nueva, pero se puede jugar con la que hay.</summary>
        public bool PuedeJugarSinActualizar => Principal == Accion.Actualizar;

        // ---------- Arranque ----------

        public async Task Arrancar()
        {
            Conocida = Json.LeerArchivo<Manifiesto>(Rutas.UltimaVersion);
            MirarInstalado();
            if (Juego.Abierto) SeguirJuego(false);
            Avisar();
            await Task.WhenAll(Buscar(), RecuperarCuenta());
        }

        private void MirarInstalado()
        {
            PreferenciasJuego.LeerIdentidad(Instalacion.Juego);
            DiscoQueFalta = Instalacion.DiscoQueFalta;
            HayJuego = Versiones.HayJuego(Instalacion.Juego);
            CopiaSuelta = Versiones.EsCopiaSuelta(Instalacion.Juego);
            var i = HayJuego ? Versiones.LeerInstalado(Instalacion.Juego) : null;
            Instalada = i?.version;
            if (i != null && Instalacion.Hecha) Versiones.Adoptar(Instalacion.Juego, i);
        }

        /// <summary>Que falta para estar al dia. Se repite si mientras se miraba ha cambiado algo.</summary>
        private async Task<Versiones.Plan> Comparar(Manifiesto m, IProgress<Avance> avance, CancellationToken parar)
        {
            while (true)
            {
                int antes = _cambios;
                var plan = await Versiones.Faltan(m, Instalacion.Juego, false, avance, parar);
                if (antes == _cambios) return plan;
            }
        }

        private void Apuntar(Versiones.Plan plan)
        {
            Pendientes = plan?.archivos.Count ?? -1;
            PorBajar = plan?.bytes ?? 0;
        }

        /// <summary>Cada poco: si han puesto o quitado el disco, si el juego se ha abierto por su cuenta, y si hace mucho que no se busca version.</summary>
        public async void Repasar()
        {
            if (_repasando) return;
            if (!Trabajando && !Jugando && !Abriendo)
            {
                _repasando = true;
                string falta = await Task.Run(() => Instalacion.DiscoQueFalta);   // un disco de red puede tardar en contestar
                _repasando = false;
                if (falta != DiscoQueFalta && !Trabajando)
                {
                    _cambios++;
                    MirarInstalado();
                    Avisar();
                    if (falta == null) { await Buscar(); return; }
                }
            }
            if (!Jugando && !Abriendo && !Trabajando && Juego.Abierto) SeguirJuego(false);
            else if (!Jugando && DateTime.UtcNow - _buscadoEn > TimeSpan.FromMinutes(30)) _ = Buscar();
        }

        // ---------- Versiones ----------

        public async Task Buscar()
        {
            if (Buscando || Trabajando) return;
            Buscando = true;
            Problema = Nota = null;
            _buscadoEn = DateTime.UtcNow;
            MirarInstalado();
            Avisar();
            try
            {
                var m = await Versiones.Consultar();
                NadaPublicado = m == null;
                if (m != null)
                {
                    if (!_recienRenovado && await Versiones.RenovarLauncher(m.launcher)) { LauncherRenovado?.Invoke(); return; }
                    Versiones.Validar(m);
                    var plan = await Comparar(m, null, CancellationToken.None);
                    Publicada = Conocida = m;   // todo a la vez: entre medias podria tocar pintar
                    Apuntar(plan);
                    Json.EscribirArchivo(Rutas.UltimaVersion, m);
                }
            }
            catch (Fallo f) { Problema = f.SinConexion && !HayJuego ? "Sin conexión. Hace falta internet para instalar el juego." : f.Message; }
            catch (Exception e) { Registro.Apuntar(e.ToString()); Problema = "No se ha podido mirar si hay versión nueva."; }
            finally { Buscando = false; Avisar(); }
        }

        /// <summary>Primera vez: deja el launcher y los accesos directos en su sitio, y baja el juego.</summary>
        public Task Instalar(bool accesoEscritorio)
        {
            try { Instalacion.Preparar(accesoEscritorio); MirarInstalado(); }
            catch (Fallo f) { Problema = f.Message; Avisar(); return Task.CompletedTask; }
            return Poner(false);
        }

        /// <summary>Actualizar, terminar lo que quedo a medias o (a fondo) verificar todos los archivos.</summary>
        public Task Poner(bool aFondo)
        {
            var m = Publicada;
            if (m == null) return Task.CompletedTask;
            return Trabajar(Paso.Comprobando, aFondo ? "Verificación parada." : "Descarga parada. Al seguir, continúa donde estaba.", async (avance, parar) =>
            {
                int puestos = await Versiones.Poner(m, Instalacion.Juego, aFondo, avance, parar);
                Instalacion.ApuntarVersion(m.version, m.BytesInstalado);
                if (aFondo) Nota = puestos == 0 ? "Todos los archivos están bien." : puestos == 1 ? "Se ha reparado un archivo." : "Se han reparado " + puestos + " archivos.";
            });
        }

        // Lo que comparten instalar, verificar, mover...: el avance, el boton de parar y los errores
        private async Task Trabajar(Paso paso, string alParar, Func<IProgress<Avance>, CancellationToken, Task> que)
        {
            if (Trabajando) return;
            if (Juego.Abierto) { if (!Jugando) SeguirJuego(false); return; }
            Avance = new Avance { paso = paso };
            Problema = Nota = null;
            _parar = new CancellationTokenSource();
            Avisar();
            try
            {
                // Los avisos de avance pueden llegar un poco tarde, con todo ya terminado
                await que(new Progress<Avance>(a => { if (Trabajando) { Avance = a; Avisar(); } }), _parar.Token);
            }
            catch (OperationCanceledException) { Nota = alParar; }
            catch (Fallo f) { Problema = f.Message; }
            catch (Exception e) { Registro.Apuntar(e.ToString()); Problema = "Algo ha fallado. Vuelve a intentarlo."; }

            _cambios++;
            MirarInstalado();
            // Es un momento: con ficha basta con mirar las fechas. Sin ella habria que leer el
            // juego entero, y si se acaba de pulsar PARAR no es cuestion de ponerse a hacerlo
            Versiones.Plan plan = null;
            bool leerlo = HayJuego && Instalada == null && _parar.IsCancellationRequested;
            if (Publicada != null && DiscoQueFalta == null && !leerlo)
                try { plan = await Comparar(Publicada, null, CancellationToken.None); }
                catch (Exception e) { Registro.Apuntar(e.ToString()); }
            Apuntar(plan);
            _parar.Dispose();
            _parar = null;
            Avisar();
        }

        // ---------- La carpeta del juego ----------

        /// <summary>
        /// Lleva el juego a otra carpeta (y lo que hubiera a medio descargar). Si aun no hay
        /// nada, solo cambia donde se va a instalar.
        /// </summary>
        public Task Mover(string a)
        {
            string de = Instalacion.Juego;
            bool habia = Instalada != null;
            return Trabajar(Paso.Moviendo, "No se ha movido: el juego sigue donde estaba.", async (avance, parar) =>
            {
                if (DiscoQueFalta == null && !CopiaSuelta) await Versiones.Mover(de, a, avance, parar);
                Instalacion.Elegir(a);
                if (DiscoQueFalta != null || CopiaSuelta) return;   // aquello no es nuestro, o no esta
                Avance = new Avance { paso = Paso.Borrando };
                Avisar();
                Nota = habia ? "El juego ya está en su carpeta nueva." : null;
                await Quitar(de);
            });
        }

        /// <summary>El juego ya esta en esa carpeta: usa esa copia y mira si le falta algo.</summary>
        public Task Usar(string carpeta)
        {
            Instalacion.Elegir(carpeta);
            _cambios++;
            MirarInstalado();
            var m = Publicada;
            if (m == null) return Buscar();
            return Trabajar(Paso.Comprobando, null, async (avance, parar) =>
            {
                var plan = await Comparar(m, avance, parar);
                if (plan.archivos.Count > 0 || !Instalacion.Hecha) return;
                await Versiones.Poner(m, carpeta, false, avance, parar);   // no baja nada: solo apunta que version es
                Instalacion.ApuntarVersion(m.version, m.BytesInstalado);
                Nota = "Esa copia está al día.";
            });
        }

        /// <summary>Borra una copia que ya no se usa.</summary>
        public Task Borrar(string carpeta) => Trabajar(Paso.Borrando, null, async (avance, parar) =>
        {
            Nota = "La otra copia está borrada.";
            await Quitar(carpeta);
        });

        private async Task Quitar(string carpeta)
        {
            try { await Task.Run(() => Versiones.Quitar(carpeta)); }
            catch (Exception e)
            {
                Registro.Apuntar(e.ToString());
                Nota = "No se ha podido borrar todo lo de " + carpeta + ".";
            }
        }

        public void Parar() => _parar?.Cancel();

        // ---------- Cuenta y licencia ----------

        private async Task RecuperarCuenta()
        {
            try { await Cuenta.Recuperar(); }
            catch (Exception e) { Registro.Apuntar(e.ToString()); }
            CuentaPendiente = false;
            Avisar();
            await ComprobarLicencia();
        }

        /// <summary>Devuelve null si ha ido bien, o el error para el jugador.</summary>
        public async Task<string> Entrar(string usuario, string contrasena, bool crear)
        {
            string error = crear ? await Cuenta.Crear(usuario, contrasena) : await Cuenta.Entrar(usuario, contrasena);
            if (error == null)
            {
                Licencia.Olvidar();
                Problema = null;
                _ = ComprobarLicencia();
            }
            Avisar();
            return error;
        }

        public void Salir()
        {
            Cuenta.Salir();
            Licencia.Olvidar();
            ErrorLicencia = null;
            Avisar();
        }

        public Task ComprobarLicencia()
        {
            // Con el juego abierto no: le anularia el ticket (ver Licencia)
            if (!Cuenta.Conectada || Jugando || Juego.Abierto) return Task.CompletedTask;
            return _comprobando ?? (_comprobando = ComprobarLicenciaAhora());
        }

        private async Task ComprobarLicenciaAhora()
        {
            ErrorLicencia = null;
            await Task.Yield();   // que _comprobando quede apuntado antes de pintar
            Avisar();
            try { await Licencia.Comprobar(); }
            catch (Fallo f) { ErrorLicencia = f.SinConexion ? f.Message : "No se ha podido comprobar la licencia."; }
            catch (Exception e) { Registro.Apuntar(e.ToString()); ErrorLicencia = "No se ha podido comprobar la licencia."; }
            finally { _comprobando = null; Avisar(); }
        }

        // ---------- Jugar ----------

        public async Task Jugar()
        {
            if (Trabajando || Jugando || Abriendo) return;
            Abriendo = true;
            Problema = Nota = null;
            Avisar();
            try
            {
                // Una pregunta de la licencia a medias podria anular el ticket del juego
                if (_comprobando != null) await Task.WhenAny(_comprobando, Task.Delay(10000));
                await Juego.Abrir();
                await Juego.EsperarVentana();
            }
            catch (Fallo f) { Problema = f.Message; }
            Abriendo = false;
            if (Problema != null) { Avisar(); return; }
            SeguirJuego(true);
        }

        private async void SeguirJuego(bool nuestro)
        {
            Jugando = true;
            Avisar();
            if (nuestro) JuegoAbierto?.Invoke();
            bool bien = await Juego.EsperarFin();
            Jugando = false;
            Avisar();
            JuegoCerrado?.Invoke(bien);
            if (bien) _ = Buscar();   // en una partida larga puede haber salido una version nueva
            if (!Licencia.Comprobada) await ComprobarLicencia();
        }
    }
}
