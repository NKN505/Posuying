using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Posuying > Entorno > Generar arboles
//
// Hace por codigo los arboles del bosque (Historia y Arcade): varios distintos de cada
// tipo, cada uno con su tronco torcido y sus ramas al azar. Tres pasos:
//   1. Pinta la textura de una rama de pino, aguja a aguja (Arte/Bosque/Rama.png).
//   2. Construye las mallas: tronco con corteza y ramas de tarjetas dobladas.
//   3. Le hace a cada arbol dos fotos (de frente y de lado) para dibujarlo de lejos con
//      dos triangulos (Arte/Bosque/ArbolesLejos.png).
// Para que haya mas variedad o cambiar formas: tocar Tipos y volver a generar. Las
// posiciones del bosque no cambian.
public static class GenerarArboles
{
    private const string Arte = "Assets/_Posuying/Arte/Bosque/";
    private const string Recursos = "Assets/_Posuying/Resources/Bosque/";
    private const float Enterrado = 0.4f;
    private const int Columnas = 8, Filas = 4, FotoX = 256, FotoY = 512;   // 32 fotos: 16 arboles

    private class Tipo
    {
        public string nombre; public int cuantos;
        public float altoMin, altoMax, copaMin, copaMax, radioMin, radioMax, tronco, entrePisos;
        public int ramas; public bool seco;
    }

    // El orden importa: es el "tipo" que guarda cada arbol del bosque
    private static readonly Tipo[] Tipos =
    {
        new Tipo { nombre = "Alto",  cuantos = 5, altoMin = 14f, altoMax = 18f, copaMin = 3f,   copaMax = 5.5f, radioMin = 2.3f, radioMax = 3.1f, tronco = 0.2f, entrePisos = 0.68f, ramas = 6 },
        new Tipo { nombre = "Medio", cuantos = 4, altoMin = 9.5f, altoMax = 12.5f, copaMin = 1.4f, copaMax = 2.8f, radioMin = 1.9f, radioMax = 2.6f, tronco = 0.14f, entrePisos = 0.55f, ramas = 6 },
        new Tipo { nombre = "Joven", cuantos = 4, altoMin = 4.5f, altoMax = 7f,  copaMin = 0.3f, copaMax = 0.7f, radioMin = 1.2f, radioMax = 1.7f, tronco = 0.065f, entrePisos = 0.38f, ramas = 6 },
        new Tipo { nombre = "Seco",  cuantos = 3, altoMin = 8f,  altoMax = 12f, tronco = 0.15f, seco = true },
    };

    [MenuItem("Posuying/Entorno/Generar arboles")]
    public static void Generar() => Debug.Log("[Arboles] " + Construir());

    public static string Construir()
    {
        Directory.CreateDirectory(Arte);
        var rama = PintarRama();
        Importar(Arte + "Corteza_Color.jpg", 512, false);
        var corteza = AssetDatabase.LoadAssetAtPath<Texture2D>(Arte + "Corteza_Color.jpg");

        var cerca = Mat("MatArbol", "Posuying/Arbol");
        cerca.SetTexture("_BaseMap", rama);
        cerca.SetTexture("_Corteza", corteza);
        cerca.SetColor("_ColorCorteza", new Color(0.44f, 0.46f, 0.48f));

        // Los arboles, siempre en el mismo archivo para no perder referencias
        string ruta = Recursos + "Arboles.asset";
        var datos = AssetDatabase.LoadAssetAtPath<ArbolesDatos>(ruta);
        if (datos == null)
        {
            datos = ScriptableObject.CreateInstance<ArbolesDatos>();
            AssetDatabase.CreateAsset(datos, ruta);
        }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ruta))
            if (o is Mesh) Object.DestroyImmediate(o, true);

        var mallas = new List<Mesh>(); var tam = new List<Vector2>();
        datos.primera = new int[Tipos.Length]; datos.cuantas = new int[Tipos.Length];
        int caras = 0;
        for (int t = 0; t < Tipos.Length; t++)
        {
            datos.primera[t] = mallas.Count; datos.cuantas[t] = Tipos[t].cuantos;
            for (int k = 0; k < Tipos[t].cuantos; k++)
            {
                var m = new Arbol(Tipos[t], 1000 * (t + 1) + k).Malla();
                m.name = "Arbol" + Tipos[t].nombre + (k + 1);
                AssetDatabase.AddObjectToAsset(m, datos);
                mallas.Add(m);
                caras += (int)m.GetIndexCount(0) / 3;
                var b = m.bounds;
                float medio = Mathf.Max(Mathf.Max(-b.min.x, b.max.x), Mathf.Max(-b.min.z, b.max.z));
                tam.Add(new Vector2(medio * 2.06f, (b.max.y + Enterrado) * 1.01f));
            }
        }
        datos.mallas = mallas.ToArray();
        datos.tamFoto = tam.ToArray();
        datos.enterrado = Enterrado;

        var tarjeta = new Mesh { name = "Tarjeta" };
        tarjeta.SetVertices(new[] { new Vector3(-0.5f, 0f), new Vector3(0.5f, 0f), new Vector3(-0.5f, 1f), new Vector3(0.5f, 1f) });
        tarjeta.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        tarjeta.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one });
        tarjeta.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        AssetDatabase.AddObjectToAsset(tarjeta, datos);
        datos.tarjeta = tarjeta;

        var lejos = Mat("MatArbolLejos", "Posuying/Arbol Lejos");
        lejos.SetTexture("_BaseMap", Fotos(datos, cerca));
        lejos.SetVector("_Rejilla", new Vector4(Columnas, Filas, 0f, 0f));
        datos.cerca = cerca; datos.lejos = lejos;
        EditorUtility.SetDirty(cerca); EditorUtility.SetDirty(lejos); EditorUtility.SetDirty(datos);

        // El bosque que ya hay plantado en Historia pasa a usar estos
        string rutaBosque = Recursos + "BosqueDatos.asset";
        var bosque = AssetDatabase.LoadAssetAtPath<BosqueDatos>(rutaBosque);
        if (bosque != null) { bosque.arboles = datos; EditorUtility.SetDirty(bosque); }
        AssetDatabase.SaveAssets();
        return mallas.Count + " arboles distintos, " + caras / mallas.Count + " triangulos de media";
    }

    // ---------- Un arbol ----------

    private class Arbol
    {
        private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _t = new List<int>();
        private readonly System.Random _azar;
        private readonly float _alto, _r0, _curva, _fase, _rumbo;
        private readonly float _copa = 1e9f;   // a partir de aqui el tronco esta a la sombra de las ramas

        private float R(float a, float b) => Mathf.Lerp(a, b, (float)_azar.NextDouble());

        public Arbol(Tipo t, int semilla)
        {
            _azar = new System.Random(semilla);
            _alto = R(t.altoMin, t.altoMax);
            _r0 = t.tronco * R(0.85f, 1.2f);
            _curva = R(0.1f, 0.35f); _fase = R(0f, 6.28f); _rumbo = R(0f, 6.28f);

            if (!t.seco) _copa = R(t.copaMin, t.copaMax);
            Tubo(Eje, Grosor, -Enterrado, _alto * 0.99f, t.nombre == "Joven" ? 5 : 7, t.nombre == "Joven" ? 4 : 7, 2, 1f);
            if (t.seco) Seco(); else Pino(t);
        }

        // Por donde va el tronco: casi recto, con una curva suave
        private Vector3 Eje(float y)
        {
            float f = Mathf.Max(0f, y) / _alto, d = Mathf.Sin(f * 4.2f + _fase) - Mathf.Sin(_fase);
            return new Vector3(Mathf.Cos(_rumbo) * d * _curva, y, Mathf.Sin(_rumbo) * d * _curva);
        }

        private float Grosor(float y)
        {
            float f = Mathf.Clamp01(y / _alto);
            return _r0 * (Mathf.Pow(1f - f, 0.85f) + 0.03f) * (1f + 0.6f * Mathf.Exp(-Mathf.Max(0f, y) * 2.5f));   // ensancha en el pie
        }

        private void Pino(Tipo t)
        {
            float copa = _copa, radio = R(t.radioMin, t.radioMax);
            float forma = R(0.65f, 1f), pelado = R(0.04f, 0.16f);
            float ladoFlojo = R(0f, 6.28f), flojo = R(0f, 0.3f);   // un lado con menos ramas largas
            float giro = R(0f, 6.28f);

            // Munones secos por debajo de la copa
            for (float y = Mathf.Max(1.2f, copa * 0.45f); y < copa; y += R(0.35f, 0.9f))
                Palo(Eje(y), R(0f, 6.28f), R(-0.2f, 0.25f), R(0.25f, 0.9f), 0.025f);

            for (float y = copa; y < _alto - 0.35f; y += t.entrePisos * R(0.75f, 1.25f))
            {
                float f = (y - copa) / (_alto - copa);
                // Las de abajo del todo ya flojean; luego se van acortando hacia la punta
                float largoPiso = radio * Mathf.Pow(1f - f, forma) * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(f * 6f)) + 0.25f;
                int n = t.ramas + (_azar.NextDouble() < 0.35 ? 1 : 0) - (f > 0.8f ? 1 : 0);
                giro += 2.4f;
                for (int k = 0; k < n; k++)
                {
                    if (_azar.NextDouble() < pelado) continue;
                    float a = giro + k * 6.283f / n + R(-0.3f, 0.3f);
                    float largo = largoPiso * R(0.72f, 1.18f) * (1f - flojo * Mathf.Max(0f, Mathf.Cos(a - ladoFlojo)));
                    // Abajo cuelgan, arriba apuntan al cielo
                    Rama(y + R(-0.55f, 0.55f) * t.entrePisos, a, largo, Mathf.Lerp(-0.05f, 0.75f, f) + R(-0.12f, 0.12f), Mathf.Lerp(0.32f, 0.1f, f), f);
                }
            }
            // La guia: la punta del arbol
            for (int k = 0; k < 2; k++) Guia(k * 1.57f + giro);
        }

        // Una rama: tarjeta con la forma de un tejadillo, que cae hacia la punta
        private void Rama(float y, float rumbo, float largo, float subida, float caida, float f)
        {
            Vector3 pie = Eje(y), h = new Vector3(Mathf.Cos(rumbo), 0f, Mathf.Sin(rumbo)), lado = new Vector3(-h.z, 0f, h.x);
            float ancho = largo * R(0.72f, 0.95f) * 0.5f, u0 = _azar.NextDouble() < 0.5 ? 0f : 0.5f, tono = R(0f, 1f);
            float ladeo = R(-0.25f, 0.25f), pliegue = R(0.6f, 1.05f);
            int tramos = largo > 0.9f ? 2 : 1, i0 = _v.Count;
            for (int s = 0; s <= tramos; s++)
            {
                float q = s / (float)tramos;
                Vector3 p = pie + h * (largo * q * Mathf.Cos(subida)) + Vector3.up * (largo * (Mathf.Sin(subida) * q - caida * q * q));
                float luz = Mathf.Lerp(0.4f, 1f, q) * Mathf.Lerp(0.7f, 1f, f);   // dentro de la copa, mas oscuro
                for (int l = -1; l <= 1; l++)
                {
                    Vector3 abajo = Vector3.down * (ancho * (Mathf.Abs(l) * pliegue + l * ladeo));
                    Punto(p + lado * (l * ancho) + abajo, (h * 0.6f + Vector3.up * 0.65f + lado * (l * 0.35f)).normalized,
                          new Vector2(u0 + (l + 1) * 0.25f, q), new Color(luz, q * Mathf.Min(1f, largo * 0.5f), tono));
                }
            }
            for (int s = 0; s < tramos; s++)
                for (int l = 0; l < 2; l++) Cuadro(i0 + s * 3 + l, i0 + s * 3 + l + 1, i0 + s * 3 + l + 3, i0 + s * 3 + l + 4);
        }

        private void Guia(float rumbo)
        {
            Vector3 lado = new Vector3(Mathf.Cos(rumbo), 0f, Mathf.Sin(rumbo)) * 0.28f, b = Eje(_alto - 0.75f), p = Eje(_alto) + Vector3.up * 0.15f;
            int i = _v.Count; var c = new Color(0.95f, 0.3f, 0.6f);
            Punto(b - lado, (Vector3.up - lado).normalized, new Vector2(0f, 0.2f), c);
            Punto(b + lado, (Vector3.up + lado).normalized, new Vector2(0.5f, 0.2f), c);
            Punto(p - lado, (Vector3.up - lado).normalized, new Vector2(0f, 1f), c);
            Punto(p + lado, (Vector3.up + lado).normalized, new Vector2(0.5f, 1f), c);
            Cuadro(i, i + 1, i + 2, i + 3);
        }

        // Arbol muerto: ramas peladas que se van partiendo
        private void Seco()
        {
            int n = _azar.Next(9, 14);
            for (int k = 0; k < n; k++)
            {
                float y = Mathf.Lerp(_alto * 0.22f, _alto * 0.95f, (k + R(0f, 1f)) / n);
                float largo = Mathf.Lerp(2.6f, 0.7f, y / _alto) * R(0.5f, 1.2f);
                float a = k * 2.4f + R(-0.5f, 0.5f), sube = R(0.1f, 0.8f);
                Vector3 fin = Palo(Eje(y), a, sube, largo, Grosor(y) * 0.38f);
                for (int j = 0; j < 2 && largo > 1f; j++)
                    Palo(Vector3.Lerp(Eje(y), fin, R(0.4f, 0.85f)), a + (j == 0 ? 1f : -1f) * R(0.5f, 1.1f), sube + R(-0.4f, 0.5f), largo * R(0.25f, 0.5f), 0.022f);
            }
        }

        // Un palo recto y afilado
        private Vector3 Palo(Vector3 pie, float rumbo, float sube, float largo, float grosor)
        {
            Vector3 d = new Vector3(Mathf.Cos(rumbo) * Mathf.Cos(sube), Mathf.Sin(sube), Mathf.Sin(rumbo) * Mathf.Cos(sube));
            Tubo(q => pie + d * q, q => Mathf.Lerp(grosor, 0.006f, q / largo), 0f, largo, 3, 1, 1, 0.8f);
            return pie + d * largo;
        }

        private void Tubo(System.Func<float, Vector3> eje, System.Func<float, float> grosor, float desde, float hasta, int lados, int tramos, int vueltas, float luz)
        {
            int i0 = _v.Count;
            float fase = R(0f, 6.28f);
            for (int s = 0; s <= tramos; s++)
            {
                float q = Mathf.Lerp(desde, hasta, Mathf.Pow(s / (float)tramos, 1.4f));
                Vector3 c = eje(q), d = (eje(q + 0.05f) - eje(q - 0.05f)).normalized;
                Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, b = Vector3.Cross(d, a);
                for (int k = 0; k <= lados; k++)
                {
                    float ang = k * Mathf.PI * 2f / lados;
                    Vector3 n = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
                    float bulto = 1f + 0.12f * Mathf.Sin(ang * 2f + fase + q * 0.7f);
                    Punto(c + n * (grosor(q) * bulto), n, new Vector2(2f + k * vueltas / (float)lados, q * 0.6f), new Color(c.y > _copa ? luz * 0.45f : luz, 0f, 0.5f));
                }
            }
            for (int s = 0; s < tramos; s++)
                for (int k = 0; k < lados; k++)
                {
                    int i = i0 + s * (lados + 1) + k;
                    Cuadro(i, i + 1, i + lados + 1, i + lados + 2);
                }
        }

        private void Punto(Vector3 p, Vector3 n, Vector2 uv, Color c) { _v.Add(p); _n.Add(n); _uv.Add(uv); _c.Add(c); }
        private void Cuadro(int a, int b, int c, int d) { _t.AddRange(new[] { a, c, b, b, c, d }); }

        public Mesh Malla()
        {
            var m = new Mesh();
            m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv); m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            m.Optimize();
            return m;
        }
    }

    // ---------- La rama, pintada aguja a aguja ----------

    // Dos ramas distintas, una en cada mitad. Abajo el tronco, arriba la punta
    private static Texture2D PintarRama()
    {
        const int w = 1024, h = 1024;
        var px = new Color[w * h];
        for (int mitad = 0; mitad < 2; mitad++)
        {
            var azar = new System.Random(40 + mitad);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)azar.NextDouble());
            int x0 = mitad * 512;
            float curva = R(-18f, 18f);
            Vector2 Centro(float y) => new Vector2(x0 + 256f + Mathf.Sin(y / h * 3.1f) * curva, y);

            for (float y = 40f; y < 960f; y += mitad == 0 ? 34f : 42f)
                for (int s = -1; s <= 1; s += 2)
                {
                    if (azar.NextDouble() < (mitad == 0 ? 0.04 : 0.12)) continue;
                    float f = y / h;
                    float largo = 262f * Mathf.Min(1f, 0.45f + f * 2.2f) * Mathf.Pow(1f - f, 0.6f) * R(0.75f, 1.08f) + 26f;
                    float ang = R(0.75f, 1.05f);   // desde el eje de la rama
                    Vector2 a = Centro(y + R(-9f, 9f)), d = new Vector2(Mathf.Sin(ang) * s, Mathf.Cos(ang));
                    largo = Mathf.Min(largo, 226f / Mathf.Abs(d.x));
                    Ramilla(a, d, largo);
                }
            for (float y = 0f; y < 985f; y += 6f) Linea(Centro(y), Centro(y + 7f), Mathf.Lerp(6f, 1.5f, y / h), new Color(0.2f, 0.15f, 0.1f), x0);
            Agujas(Centro(60f), Centro(985f), 0.8f);

            void Ramilla(Vector2 a, Vector2 d, float largo)
            {
                Vector2 b = a + d * largo + Vector2.up * largo * 0.1f;
                Agujas(a, b, 1f);
                Linea(a, b, 2.2f, new Color(0.22f, 0.17f, 0.1f), x0);
            }
            void Agujas(Vector2 a, Vector2 b, float tam)
            {
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x);
                float largo = (b - a).magnitude;
                for (float q = 0f; q < largo; q += 3.2f)
                    for (int s = -1; s <= 1; s++)
                    {
                        float punta = q / largo;
                        Vector2 dir = (d * R(0.7f, 1.1f) + n * (s * R(0.55f, 1f))).normalized;
                        float l = R(17f, 29f) * tam * Mathf.Lerp(1f, 0.75f, punta);
                        float luz = R(0.65f, 1.1f) * Mathf.Lerp(0.8f, 1.25f, punta);
                        Color c = Color.Lerp(new Color(0.13f, 0.21f, 0.11f), new Color(0.24f, 0.31f, 0.14f), (float)azar.NextDouble()) * luz;
                        if (azar.NextDouble() < 0.03) c = new Color(0.32f, 0.24f, 0.12f);   // alguna seca
                        Vector2 p = a + d * q;
                        Linea(p, p + dir * l, 2.6f, c, x0);
                    }
            }
        }

        // Trazo con el borde suave, sin salirse de su mitad
        void Linea(Vector2 a, Vector2 b, float grosor, Color c, int desdeX)
        {
            float g = grosor * 0.5f + 1f;
            int ix0 = Mathf.Max(desdeX + 3, (int)(Mathf.Min(a.x, b.x) - g)), ix1 = Mathf.Min(desdeX + 508, (int)(Mathf.Max(a.x, b.x) + g));
            int iy0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - g)), iy1 = Mathf.Min(h - 5, (int)(Mathf.Max(a.y, b.y) + g));
            Vector2 ab = b - a; float l2 = Mathf.Max(0.001f, ab.sqrMagnitude);
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    var p = new Vector2(x, y);
                    float q = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                    float cubre = Mathf.Clamp01(grosor * 0.5f * (1f - q * 0.4f) + 0.5f - (a + ab * q - p).magnitude);
                    if (cubre <= 0f) continue;
                    Color v = px[y * w + x];
                    float alfa = Mathf.Max(v.a, cubre);
                    px[y * w + x] = v.a <= 0f ? new Color(c.r, c.g, c.b, cubre) : new Color(Mathf.Lerp(v.r, c.r, cubre), Mathf.Lerp(v.g, c.g, cubre), Mathf.Lerp(v.b, c.b, cubre), alfa);
                }
        }

        return Guardar(px, w, h, "Rama.png", 1024);
    }

    // Guarda la imagen; lo transparente se rellena del color medio para que no salgan bordes negros
    private static Texture2D Guardar(Color[] px, int w, int h, string nombre, int maximo)
    {
        Color suma = Color.clear; float n = 0f;
        foreach (var p in px) if (p.a > 0.5f) { suma += p; n++; }
        suma /= Mathf.Max(1f, n);
        for (int i = 0; i < px.Length; i++) if (px[i].a <= 0f) px[i] = new Color(suma.r, suma.g, suma.b, 0f);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        File.WriteAllBytes(Arte + nombre, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(Arte + nombre);
        Importar(Arte + nombre, maximo, true);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Arte + nombre);
    }

    private static void Importar(string ruta, int maximo, bool recorte)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.maxTextureSize = maximo;
        imp.wrapMode = recorte ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        imp.alphaIsTransparency = recorte;
        imp.anisoLevel = recorte ? 2 : 4;
        // Que las agujas no desaparezcan al alejarse
        imp.mipMapsPreserveCoverage = recorte;
        imp.alphaTestReferenceValue = 0.4f;
        imp.SaveAndReimport();
    }

    // ---------- Las fotos ----------

    private static Texture2D Fotos(ArbolesDatos datos, Material mat)
    {
        const int S = 4;   // se hacen grandes y se reducen: bordes suaves
        int w = Columnas * FotoX, h = Filas * FotoY, pase = mat.FindPass("Foto");
        var px = new Color[w * h];
        var rt = new RenderTexture(FotoX * S, FotoY * S, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var lee = new Texture2D(FotoX * S, FotoY * S, TextureFormat.RGBA32, false);
        for (int v = 0; v < datos.mallas.Length; v++)
            for (int lado = 0; lado < 2; lado++)
            {
                Vector2 t = datos.tamFoto[v];
                Vector3 desde = lado == 0 ? Vector3.forward : Vector3.right;
                var centro = new Vector3(0f, t.y * 0.5f - Enterrado, 0f);
                // La camara de Unity mira hacia -Z en su espacio
                var vista = Matrix4x4.TRS(centro + desde * 20f, Quaternion.LookRotation(-desde), new Vector3(1f, 1f, -1f)).inverse;
                var proy = Matrix4x4.Ortho(-t.x * 0.5f, t.x * 0.5f, -t.y * 0.5f, t.y * 0.5f, 1f, 40f);
                var cmd = new CommandBuffer();
                cmd.SetRenderTarget(rt);
                cmd.ClearRenderTarget(true, true, Color.clear);
                cmd.SetViewProjectionMatrices(vista, proy);
                cmd.DrawMesh(datos.mallas[v], Matrix4x4.identity, mat, 0, pase);
                Graphics.ExecuteCommandBuffer(cmd);
                cmd.Release();

                RenderTexture.active = rt;
                lee.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = null;
                var grande = lee.GetPixels32();
                int foto = v * 2 + lado, cx = foto % Columnas * FotoX, cy = foto / Columnas * FotoY;
                for (int y = 0; y < FotoY; y++)
                    for (int x = 0; x < FotoX; x++)
                    {
                        if (x == 0 || y == FotoY - 1 || x == FotoX - 1) continue;   // margen entre fotos
                        float r = 0f, g = 0f, b = 0f; int n = 0;
                        for (int j = 0; j < S; j++)
                            for (int i = 0; i < S; i++)
                            {
                                var c = grande[(y * S + j) * FotoX * S + x * S + i];
                                if (c.a < 128) continue;
                                r += c.r; g += c.g; b += c.b; n++;
                            }
                        if (n > 0) px[(cy + y) * w + cx + x] = new Color(r / n / 255f, g / n / 255f, b / n / 255f, n / (float)(S * S));
                    }
            }
        Object.DestroyImmediate(rt); Object.DestroyImmediate(lee);
        return Guardar(px, w, h, "ArbolesLejos.png", 2048);
    }

    private static Material Mat(string nombre, string shader)
    {
        string ruta = Arte + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.enableInstancing = true;
        return m;
    }
}
