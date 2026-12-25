using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Posuying.Launcher
{
    // Leer y escribir JSON con lo que ya trae Windows. Una biblioteca aparte serian
    // archivos .dll sueltos al lado del launcher, y tiene que ser uno solo.
    // Las clases que se leen tienen que ser publicas, con campos publicos.
    public static class Json
    {
        public static T Leer<T>(string texto) where T : class
        {
            using (var m = new MemoryStream(Encoding.UTF8.GetBytes(texto.TrimStart('\uFEFF'))))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(m);
        }

        public static string Escribir<T>(T objeto, bool legible = false)
        {
            using (var m = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(m, Encoding.UTF8, false, legible, "  "))
                    new DataContractJsonSerializer(typeof(T)).WriteObject(w, objeto);
                return Encoding.UTF8.GetString(m.ToArray());
            }
        }

        public static T LeerArchivo<T>(string ruta) where T : class
        {
            try { return File.Exists(ruta) ? Leer<T>(File.ReadAllText(ruta)) : null; }
            catch (System.Exception) { return null; }   // a medio escribir o estropeado: como si no estuviera
        }

        public static void EscribirArchivo<T>(string ruta, T objeto)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            // Primero aparte y luego en su sitio: si se corta a medias, queda el de antes
            string nuevo = ruta + ".tmp";
            File.WriteAllText(nuevo, Escribir(objeto, true));
            if (File.Exists(ruta)) File.Delete(ruta);
            File.Move(nuevo, ruta);
        }
    }
}
