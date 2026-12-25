using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Posuying.Launcher
{
    // El dialogo de Windows para elegir una carpeta. .NET Framework solo trae el antiguo (un
    // arbol pequeno, sin barra de direcciones), asi que se llama al moderno directamente.
    public static class DialogoCarpeta
    {
        /// <summary>La carpeta elegida, o null si se cancela.</summary>
        public static string Elegir(Window duena, string titulo, string empezarEn)
        {
#if DEBUG
            // Pruebas: la carpeta que se "elige" va en <datos>\carpeta.txt
            string pedido = Path.Combine(Rutas.Datos, "carpeta.txt");
            if (File.Exists(pedido)) { string c = File.ReadAllText(pedido).Trim(); File.Delete(pedido); return c; }
#endif
            var d = (IFileDialog)new FileOpenDialog();
            try
            {
                d.GetOptions(out uint o);
                d.SetOptions(o | 0x20 /* carpetas */ | 0x40 /* solo de disco */ | 0x8 /* sin cambiar la carpeta actual */);
                d.SetTitle(titulo);
                d.SetOkButtonLabel("Elegir esta carpeta");

                // Si la de ahora aun no existe, la mas cercana que exista
                while (!string.IsNullOrEmpty(empezarEn) && !Directory.Exists(empezarEn)) empezarEn = Path.GetDirectoryName(empezarEn);
                if (!string.IsNullOrEmpty(empezarEn))
                {
                    var id = typeof(IShellItem).GUID;
                    if (SHCreateItemFromParsingName(empezarEn, IntPtr.Zero, ref id, out var desde) == 0) d.SetFolder(desde);
                }

                if (d.Show(new WindowInteropHelper(duena).Handle) != 0) return null;
                d.GetResult(out var elegida);
                elegida.GetDisplayName(0x80058000 /* la ruta */, out string ruta);
                return ruta;
            }
            finally { Marshal.ReleaseComObject(d); }
        }

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialog { }

        // El orden importa: es el de la tabla de funciones de Windows (ShObjIdl.h)
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr duena);
            void SetFileTypes(uint cuantos, IntPtr tipos);
            void SetFileTypeIndex(uint cual);
            void GetFileTypeIndex(out uint cual);
            void Advise(IntPtr quien, out uint numero);
            void Unadvise(uint numero);
            void SetOptions(uint opciones);
            void GetOptions(out uint opciones);
            void SetDefaultFolder(IShellItem carpeta);
            void SetFolder(IShellItem carpeta);
            void GetFolder(out IShellItem carpeta);
            void GetCurrentSelection(out IShellItem elegida);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string nombre);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string nombre);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string titulo);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string texto);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string texto);
            void GetResult(out IShellItem elegida);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr contexto, ref Guid que, ref Guid tipo, out IntPtr resultado);
            void GetParent(out IShellItem padre);
            void GetDisplayName(uint forma, [MarshalAs(UnmanagedType.LPWStr)] out string nombre);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string ruta, IntPtr contexto, ref Guid tipo, out IShellItem elemento);
    }
}
