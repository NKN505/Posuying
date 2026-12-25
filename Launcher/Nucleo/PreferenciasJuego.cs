using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Posuying.Launcher
{
    // Lo que el juego tiene guardado en este PC (PlayerPrefs de Unity), leido y escrito en
    // el mismo sitio: el registro de Windows. Asi lo que se cambia en el launcher y lo que
    // se cambia en Opciones es siempre lo mismo, sin copiar nada de un lado a otro.
    //
    // Solo con el juego cerrado: lo lee todo al abrirse y lo vuelve a escribir al salir.
    public static class PreferenciasJuego
    {
        // Empresa y nombre del juego en Unity (Project Settings > Player). El juego instalado
        // los lleva escritos en app.info: se cogen de ahi por si algun dia cambian.
        private static string _clave = @"Software\DefaultCompany\Posuying";

#if DEBUG
        /// <summary>Pruebas: que no toque los ajustes de verdad.</summary>
        public static void Aislar() => _clave = @"Software\DefaultCompany\PosuyingPruebas";
#endif

        public static void LeerIdentidad(string carpetaJuego)
        {
            try
            {
                string[] l = File.ReadAllLines(Path.Combine(carpetaJuego, "Posuying_Data", "app.info"));
                if (l.Length >= 2 && l[0].Length > 0 && l[1].Length > 0) _clave = @"Software\" + l[0].Trim() + @"\" + l[1].Trim();
            }
            catch (Exception) { }   // aun sin instalar
        }

        // Unity anade a cada nombre una huella de su texto
        private static string Nombre(string clave)
        {
            uint h = 5381;
            foreach (char c in clave) h = (h * 33) ^ c;
            return clave + "_h" + h;
        }

        private static object Leer(string clave)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(_clave)) return k?.GetValue(Nombre(clave)); }
            catch (Exception) { return null; }
        }

        public static int Entero(string clave, int siNoHay) => Leer(clave) is int v ? v : siNoHay;

        // Unity guarda los decimales de forma peculiar: los 8 bytes de un double, pero marcados
        // como un entero de 4. Windows los devuelve como un long.
        public static float Decimal(string clave, float siNoHay) =>
            Leer(clave) is long v ? (float)BitConverter.Int64BitsToDouble(v) : siNoHay;

        public static string Texto(string clave) =>
            Leer(clave) is byte[] b ? Encoding.UTF8.GetString(b).TrimEnd('\0') : null;

        public static void Poner(string clave, int valor)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(_clave)) k.SetValue(Nombre(clave), valor, RegistryValueKind.DWord);
        }

        public static void Poner(string clave, float valor)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(_clave))
            {
                byte[] b = BitConverter.GetBytes((double)valor);
                int r = RegSetValueEx(k.Handle, Nombre(clave), 0, 4 /* REG_DWORD */, b, b.Length);
                if (r != 0) throw new System.ComponentModel.Win32Exception(r);
            }
        }

        public static void Borrar(string clave)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(_clave, true)) k?.DeleteValue(Nombre(clave), false); }
            catch (Exception e) { Registro.Apuntar("No se pudo borrar un ajuste: " + e.Message); }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegSetValueEx(Microsoft.Win32.SafeHandles.SafeRegistryHandle clave, string nombre, int cero, int tipo, byte[] datos, int largo);
    }
}
