using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Posuying.Launcher
{
    // La cuenta del jugador: la misma que usa el juego en el movil y en el navegador
    // (Assets/_Posuying/Scripts/Red/Cuenta.cs). La contrasena no se guarda nunca; lo que
    // se guarda, cifrado, es la sesion.
    public static class Cuenta
    {
        // Donde guarda el juego su sesion (perfil "build", el de cualquier jugador)
        public static string PerfilJuego = "build";
        private static string ClaveJuego => Servicios.Proyecto + "." + PerfilJuego + ".unity.services.authentication.session_token";

        public class RespUsuario { public string id; public string username; }
        public class Guardada { public string sesion; public string usuario; }
        public class RespSesion { public string idToken; public string sessionToken; public int expiresIn; public RespUsuario user; }
        public class PetSesion { public string sessionToken; }
        public class PetCuenta { public string username; public string password; }

        public static string Usuario { get; private set; } = "";
        public static string Jugador { get; private set; } = "";
        public static bool Conectada => _sesion != null;
        /// <summary>Hay una cuenta guardada, pero no se ha podido entrar en ella por falta de conexion.</summary>
        public static bool Recordada { get; private set; }
        /// <summary>Solo en pruebas: admitir las sesiones anonimas de las builds de desarrollo.</summary>
        public static bool AdmitirAnonimas;

        private static string _acceso, _sesion;
        private static DateTime _renovar;

        // ---------- Recordar la sesion ----------

        /// <summary>Vuelve a entrar en la ultima cuenta, si la hay.</summary>
        public static async Task Recuperar()
        {
            Guardada guardada = LeerGuardada();
            // La primera vez: si ya habia entrado en el juego, no hace falta volver a escribirla
            string sesion = guardada?.sesion ?? PreferenciasJuego.Texto(ClaveJuego);
            if (string.IsNullOrEmpty(sesion)) return;
            try { Aceptar(await PedirSesion("session-token", new PetSesion { sessionToken = sesion }), guardada?.usuario); }
            catch (Fallo f) when (f.SinConexion)
            {
                Recordada = guardada != null;
                Usuario = guardada?.usuario ?? "";
            }
            catch (Fallo f)
            {
                Registro.Apuntar("La sesion guardada ya no vale (" + f.Codigo + ")");
                if (guardada != null) Salir();
            }
        }

        private static Guardada LeerGuardada()
        {
            try
            {
                if (!File.Exists(Rutas.Sesion)) return null;
                var g = Json.Leer<Guardada>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Rutas.Sesion), null, DataProtectionScope.CurrentUser)));
                return string.IsNullOrEmpty(g.sesion) ? null : g;
            }
            catch (Exception) { return null; }   // copiada de otro PC o de otro usuario de Windows
        }

        private static async Task<RespSesion> PedirSesion<T>(string que, T peticion) =>
            Json.Leer<RespSesion>(await Servicios.Cuentas(que, Json.Escribir(peticion)));

        // "conocido": el nombre que ya sabiamos, por si la respuesta no lo trae
        private static void Aceptar(RespSesion r, string conocido)
        {
            string usuario = !string.IsNullOrEmpty(r.user?.username) ? r.user.username : conocido ?? "";
            if (usuario == "" && AdmitirAnonimas) usuario = "Pruebas";
            if (usuario == "") return;   // de una build de desarrollo: no es una cuenta

            _acceso = r.idToken;
            _sesion = r.sessionToken;
            _renovar = DateTime.UtcNow.AddSeconds(Math.Max(60, r.expiresIn - 600));
            Usuario = usuario;
            Jugador = r.user?.id ?? "";
            Recordada = false;

            string texto = Json.Escribir(new Guardada { sesion = _sesion, usuario = Usuario });
            try
            {
                Directory.CreateDirectory(Rutas.Datos);
                File.WriteAllBytes(Rutas.Sesion, ProtectedData.Protect(Encoding.UTF8.GetBytes(texto), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception e) { Registro.Apuntar("No se pudo recordar la sesion: " + e.Message); }
        }

        // ---------- Entrar, crear, salir ----------

        /// <summary>Devuelve null si ha ido bien, o el error para el jugador.</summary>
        public static Task<string> Entrar(string usuario, string contrasena) =>
            Probar(ValidarUsuario(usuario) ?? (string.IsNullOrEmpty(contrasena) ? "Escribe la contraseña." : null),
                   "usernamepassword/sign-in", usuario, contrasena);

        public static Task<string> Crear(string usuario, string contrasena) =>
            Probar(ValidarUsuario(usuario) ?? ValidarContrasena(contrasena), "usernamepassword/sign-up", usuario, contrasena);

        private static async Task<string> Probar(string error, string que, string usuario, string contrasena)
        {
            if (error != null) return error;
            try
            {
                Aceptar(await PedirSesion(que, new PetCuenta { username = usuario.Trim(), password = contrasena }), usuario.Trim());
                Registro.Apuntar("Sesion iniciada");
                return null;
            }
            catch (Fallo f) { return Explicar(f); }
        }

        /// <summary>Cierra la sesion en este PC, tambien la del juego.</summary>
        public static void Salir()
        {
            _acceso = _sesion = null;
            Usuario = Jugador = "";
            Recordada = false;
            try { File.Delete(Rutas.Sesion); } catch (Exception) { }
            PreferenciasJuego.Borrar(ClaveJuego);
        }

        /// <summary>El permiso para hablar con los servicios (dura una hora: se renueva solo).</summary>
        public static async Task<string> Acceso()
        {
            if (!Conectada) throw new Fallo("Inicia sesión.");
            if (DateTime.UtcNow >= _renovar) Aceptar(await PedirSesion("session-token", new PetSesion { sessionToken = _sesion }), Usuario);
            return _acceso;
        }

        // ---------- Lo que se le pasa al juego ----------

        public class SesionJuego { public string acceso; public string sesion; public string usuario; public string jugador; }

        /// <summary>Lo que necesita el juego para arrancar con la sesion iniciada (ver Lanzador.cs en el juego).</summary>
        public static async Task<string> ParaElJuego()
        {
            string acceso = await Acceso();
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(Json.Escribir(
                new SesionJuego { acceso = acceso, sesion = _sesion, usuario = Usuario, jugador = Jugador })));
        }

        // ---------- Reglas de Unity (iguales que en el juego) ----------

        public static string ValidarUsuario(string u)
        {
            u = (u ?? "").Trim();
            if (u.Length < 3 || u.Length > 20) return "El usuario debe tener entre 3 y 20 caracteres.";
            if (!Regex.IsMatch(u, @"^[A-Za-z0-9.\-@_]+$")) return "El usuario solo admite letras sin tilde, números y . - @ _";
            return null;
        }

        public static string ValidarContrasena(string c)
        {
            c = c ?? "";
            if (c.Length < 8 || c.Length > 30) return "La contraseña debe tener entre 8 y 30 caracteres.";
            if (!Regex.IsMatch(c, "[A-Z]") || !Regex.IsMatch(c, "[a-z]") || !Regex.IsMatch(c, "[0-9]") || !Regex.IsMatch(c, "[^A-Za-z0-9]"))
                return "La contraseña necesita una mayúscula, una minúscula, un número y un símbolo.";
            return null;
        }

        private static string Explicar(Fallo f)
        {
            if (f.SinConexion) return f.Message;
            string m = f.Codigo + " " + f.Message;
            if (m.Contains("WRONG_USERNAME_PASSWORD") || m.Contains("Invalid username or password")) return "Usuario o contraseña incorrectos.";
            if (m.Contains("EXISTS") || m.Contains("already exists") || m.Contains("already taken")) return "Ese usuario ya existe. Elige otro o entra con el tuyo.";
            if (m.Contains("BANNED")) return "Esta cuenta está bloqueada.";
            return "No se pudo: " + f.Message;
        }
    }
}
