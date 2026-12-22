using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Posuying > Entorno > Generar bosque
//
// Rodea el mapa jugable de un pinar oscuro y del suelo donde se asienta (fuera del
// mapa no habia nada: la bruma tapaba el vacio). Lo deja todo en Resources/Bosque;
// al jugar lo dibuja Bosque.cs. No toca la escena.
//
// Como funciona:
//   1. Una rejilla de 4 m sobre el mapa y 110 m alrededor. Un rayo hacia abajo en cada
//      celda dice si es mapa (hay algo) o fuera (vacio).
//   2. Para cada celda de fuera: a que distancia esta del mapa y a que altura esta el
//      borde mas cercano (el suelo, no los tejados).
//   3. El suelo sale de esas alturas: pegado al borde a su misma altura y subiendo poco a
//      poco hacia fuera, con lomas suaves.
//   4. Los pinos, por toda la franja, mas apretados cerca del borde. Aqui solo se decide
//      donde van; los arboles en si los hace GenerarArboles.
public static class GenerarBosque
{
    private const string Carpeta = "Assets/_Posuying/Resources/Bosque";
    private const float Celda = 4f;
    private const float Franja = 100f;       // metros de bosque por fuera del mapa
    private const float Separacion = 4f;     // entre pinos (con desorden)
    private const int Semilla = 2026;

    // Tipos de arbol, en el mismo orden que en GenerarArboles: cuantos salen y de que tamano
    private struct Tipo { public float peso, escalaMin, escalaMax; }

    private static readonly Tipo[] Tipos =
    {
        new Tipo { peso = 0.38f, escalaMin = 0.85f, escalaMax = 1.3f },    // alto
        new Tipo { peso = 0.34f, escalaMin = 0.85f, escalaMax = 1.25f },   // medio
        new Tipo { peso = 0.21f, escalaMin = 0.7f,  escalaMax = 1.15f },   // joven
        new Tipo { peso = 0.07f, escalaMin = 0.8f,  escalaMax = 1.2f },    // seco
    };

    [MenuItem("Posuying/Entorno/Generar bosque")]
    public static void Generar()
    {
        string escena = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (escena != "Mapa" && !EditorUtility.DisplayDialog("Generar bosque",
                "La escena abierta es \"" + escena + "\", no el mapa. ¿Generar igualmente para esta escena?", "Sí", "Cancelar"))
            return;

        try
        {
            EditorUtility.DisplayProgressBar("Generar bosque", "Midiendo el mapa...", 0.1f);
            string resumen = Construir(escena);
            Debug.Log("[Bosque] " + resumen);
            EditorUtility.DisplayDialog("Generar bosque", resumen, "Vale");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    public static string Construir(string escena)
    {
        Physics.SyncTransforms();
        var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
        if (tri.vertices.Length == 0) return "La escena no tiene NavMesh: no se sabe donde esta el mapa.";
        var limites = new Bounds(tri.vertices[0], Vector3.zero);
        foreach (var v in tri.vertices) limites.Encapsulate(v);

        float margen = Franja + 10f;
        float x0 = limites.min.x - margen, z0 = limites.min.z - margen;
        int nx = Mathf.CeilToInt((limites.size.x + 2f * margen) / Celda) + 1;
        int nz = Mathf.CeilToInt((limites.size.z + 2f * margen) / Celda) + 1;
        float techo = limites.max.y + 200f;
        int capas = ~(1 << 2);   // todo menos "Ignore Raycast"

        // 1. Mapa o vacio, y la altura del suelo en cada celda del mapa
        var dentro = new bool[nx, nz];
        var altura = new float[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var p = new Vector3(x0 + i * Celda, techo, z0 + j * Celda);
                if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, techo - limites.min.y + 300f, capas, QueryTriggerInteraction.Ignore))
                    continue;
                dentro[i, j] = true;
                float y = hit.point.y;
                // Si es un tejado, la altura del suelo de al lado (la de la calle)
                if (UnityEngine.AI.NavMesh.SamplePosition(hit.point, out UnityEngine.AI.NavMeshHit nh, 8f, UnityEngine.AI.NavMesh.AllAreas)
                    && nh.position.y < y - 0.5f)
                    y = nh.position.y;
                altura[i, j] = y;
            }

        // Solo cuenta como "fuera" lo que conecta con el exterior: los huecos entre
        // trozos del mapa no son bosque
        var fuera = new bool[nx, nz];
        var cola = new Queue<Vector2Int>();
        for (int i = 0; i < nx; i++) { Sembrar(i, 0); Sembrar(i, nz - 1); }
        for (int j = 0; j < nz; j++) { Sembrar(0, j); Sembrar(nx - 1, j); }
        void Sembrar(int i, int j) { if (!dentro[i, j] && !fuera[i, j]) { fuera[i, j] = true; cola.Enqueue(new Vector2Int(i, j)); } }
        while (cola.Count > 0)
        {
            var c = cola.Dequeue();
            if (c.x > 0) Sembrar(c.x - 1, c.y);
            if (c.x < nx - 1) Sembrar(c.x + 1, c.y);
            if (c.y > 0) Sembrar(c.x, c.y - 1);
            if (c.y < nz - 1) Sembrar(c.x, c.y + 1);
        }

        // 2. Distancia al mapa (transformada de distancia 3-4) y altura del borde mas cercano
        const float Inf = 1e9f;
        var dist = new float[nx, nz];
        var origen = new float[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                dist[i, j] = dentro[i, j] ? 0f : Inf;
                origen[i, j] = altura[i, j];
            }
        void Probar(int i, int j, int ni, int nj, float w)
        {
            if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) return;
            if (dist[ni, nj] + w < dist[i, j]) { dist[i, j] = dist[ni, nj] + w; origen[i, j] = origen[ni, nj]; }
        }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                if (dentro[i, j]) continue;
                Probar(i, j, i - 1, j, 3f); Probar(i, j, i, j - 1, 3f); Probar(i, j, i - 1, j - 1, 4f); Probar(i, j, i + 1, j - 1, 4f);
            }
        for (int j = nz - 1; j >= 0; j--)
            for (int i = nx - 1; i >= 0; i--)
            {
                if (dentro[i, j]) continue;
                Probar(i, j, i + 1, j, 3f); Probar(i, j, i, j + 1, 3f); Probar(i, j, i + 1, j + 1, 4f); Probar(i, j, i - 1, j + 1, 4f);
            }

        float Metros(int i, int j) => dist[i, j] / 3f * Celda;

        // Las alturas de origen, suavizadas: entre trozos del mapa a distinta altura no hay escalones
        for (int pasada = 0; pasada < 4; pasada++)
        {
            var copia = (float[,])origen.Clone();
            for (int i = 1; i < nx - 1; i++)
                for (int j = 1; j < nz - 1; j++)
                {
                    if (!fuera[i, j]) continue;
                    float suma = 0f; int n = 0;
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                            if (fuera[i + di, j + dj] || dentro[i + di, j + dj]) { suma += copia[i + di, j + dj]; n++; }
                    origen[i, j] = suma / n;
                }
        }

        // 3. El suelo: alturas en cada celda incluida
        var incluida = new bool[nx, nz];
        var suelo = new float[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (fuera[i, j] && Metros(i, j) <= Franja + Celda)
                {
                    float m = Metros(i, j);
                    float x = x0 + i * Celda, z = z0 + j * Celda;
                    float subida = m < 12f ? 0f : (m - 12f) * 0.045f;
                    float lomas = (Mathf.PerlinNoise(x * 0.025f + 11f, z * 0.025f + 7f) - 0.5f) * 6f * Mathf.SmoothStep(0f, 1f, (m - 10f) / 35f);
                    suelo[i, j] = origen[i, j] - 0.35f + subida + lomas;
                    incluida[i, j] = true;
                }
                else if (dentro[i, j] && TocaFuera(i, j))
                {
                    // El primer anillo del mapa: el suelo del bosque se mete por debajo del borde
                    suelo[i, j] = altura[i, j] - 1.5f;
                    incluida[i, j] = true;
                }
            }
        bool TocaFuera(int i, int j)
        {
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    int a = i + di, b = j + dj;
                    if (a >= 0 && b >= 0 && a < nx && b < nz && fuera[a, b]) return true;
                }
            return false;
        }

        Mesh mallaSuelo = MallaSuelo(nx, nz, x0, z0, incluida, suelo);

        // 4. Los pinos
        var rnd = new System.Random(Semilla);
        float pesoTotal = 0f;
        foreach (var t in Tipos) pesoTotal += t.peso;

        var pos = new List<Vector3>(); var rumbo = new List<float>(); var escala = new List<float>(); var tipo = new List<byte>();
        float ancho = (nx - 1) * Celda, largo = (nz - 1) * Celda;
        for (float gx = 0f; gx <= ancho; gx += Separacion)
            for (float gz = 0f; gz <= largo; gz += Separacion)
            {
                float px = gx + ((float)rnd.NextDouble() - 0.5f) * Separacion * 0.8f;
                float pz = gz + ((float)rnd.NextDouble() - 0.5f) * Separacion * 0.8f;
                int ci = Mathf.Clamp(Mathf.RoundToInt(px / Celda), 0, nx - 1);
                int cj = Mathf.Clamp(Mathf.RoundToInt(pz / Celda), 0, nz - 1);
                if (!fuera[ci, cj]) continue;
                float m = Metros(ci, cj);
                if (m > Franja) continue;

                // Mas apretados junto al borde: tapan la vista y "cierran" el mapa
                float prob = m < 25f ? 0.95f : Mathf.Lerp(0.95f, 0.72f, (m - 25f) / (Franja - 25f));
                if (rnd.NextDouble() > prob) continue;

                var mundo = new Vector3(x0 + px, 0f, z0 + pz);
                if (TocaMapa(mundo, techo, capas)) continue;   // ni encima de edificios ni pegado a ellos

                mundo.y = AlturaSuelo(px / Celda, pz / Celda, nx, nz, incluida, suelo) - 0.25f;

                // Tipo al azar segun su peso
                double r = rnd.NextDouble() * pesoTotal; int k = 0;
                for (; k < Tipos.Length - 1; k++) { r -= Tipos[k].peso; if (r <= 0) break; }

                pos.Add(mundo);
                rumbo.Add((float)rnd.NextDouble() * 360f);
                escala.Add(Mathf.Lerp(Tipos[k].escalaMin, Tipos[k].escalaMax, (float)rnd.NextDouble()));
                tipo.Add((byte)k);
            }

        // Ordenados por trozos de 32 m: al jugar se recorren solo los cercanos
        const float tamTrozo = 32f;
        int trozosX = Mathf.CeilToInt(ancho / tamTrozo) + 1, trozosZ = Mathf.CeilToInt(largo / tamTrozo) + 1;
        var porTrozo = new List<int>[trozosX * trozosZ];
        for (int t = 0; t < porTrozo.Length; t++) porTrozo[t] = new List<int>();
        for (int n = 0; n < pos.Count; n++)
        {
            int tx = Mathf.Clamp(Mathf.FloorToInt((pos[n].x - x0) / tamTrozo), 0, trozosX - 1);
            int tz = Mathf.Clamp(Mathf.FloorToInt((pos[n].z - z0) / tamTrozo), 0, trozosZ - 1);
            porTrozo[tz * trozosX + tx].Add(n);
        }
        var orden = new List<int>(pos.Count);
        var inicio = new int[porTrozo.Length + 1];
        for (int t = 0; t < porTrozo.Length; t++) { inicio[t] = orden.Count; orden.AddRange(porTrozo[t]); }
        inicio[porTrozo.Length] = orden.Count;

        // 5. Guardar
        Directory.CreateDirectory(Carpeta);
        string rutaDatos = Carpeta + "/BosqueDatos.asset";
        if (AssetDatabase.LoadAssetAtPath<BosqueDatos>(rutaDatos) != null) AssetDatabase.DeleteAsset(rutaDatos);

        var datos = ScriptableObject.CreateInstance<BosqueDatos>();
        datos.escena = escena;
        datos.posicion = new Vector3[orden.Count]; datos.rumbo = new float[orden.Count];
        datos.escala = new float[orden.Count]; datos.tipo = new byte[orden.Count];
        for (int n = 0; n < orden.Count; n++)
        {
            int o = orden[n];
            datos.posicion[n] = pos[o]; datos.rumbo[n] = rumbo[o]; datos.escala[n] = escala[o]; datos.tipo[n] = tipo[o];
        }
        datos.origenTrozos = new Vector2(x0, z0);
        datos.tamTrozo = tamTrozo; datos.trozosX = trozosX; datos.trozosZ = trozosZ;
        datos.inicioTrozo = inicio;

        datos.materialSuelo = CrearMaterial("MatSuelo", "Universal Render Pipeline/Lit", new Color(0.55f, 0.52f, 0.46f), false, TexturaSuelo());

        AssetDatabase.CreateAsset(datos, rutaDatos);
        mallaSuelo.name = "SueloBosque";
        AssetDatabase.AddObjectToAsset(mallaSuelo, datos);
        datos.suelo = mallaSuelo;
        datos.arboles = AssetDatabase.LoadAssetAtPath<ArbolesDatos>(Carpeta + "/Arboles.asset");
        EditorUtility.SetDirty(datos);
        AssetDatabase.SaveAssets();

        return pos.Count + " pinos en una franja de " + Franja + " m alrededor del mapa.\n" +
               "Suelo: " + mallaSuelo.vertexCount + " vertices.\n" +
               (datos.arboles == null ? "FALTAN LOS ARBOLES: usa Posuying > Entorno > Generar arboles.\n" : "") +
               "Al jugar solo se dibujan los cercanos a la camara.";
    }

    // Hay algo del mapa en el sitio o muy cerca (2,5 m)
    private static bool TocaMapa(Vector3 p, float techo, int capas)
    {
        for (int k = 0; k < 7; k++)
        {
            Vector3 o = k == 0 ? p : p + Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 2.5f;
            o.y = techo;
            if (Physics.Raycast(o, Vector3.down, 2000f, capas, QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    // Altura del suelo en un punto (en celdas), mezclando las cuatro celdas de alrededor
    private static float AlturaSuelo(float fi, float fj, int nx, int nz, bool[,] incluida, float[,] suelo)
    {
        int i = Mathf.Clamp(Mathf.FloorToInt(fi), 0, nx - 2), j = Mathf.Clamp(Mathf.FloorToInt(fj), 0, nz - 2);
        float u = Mathf.Clamp01(fi - i), v = Mathf.Clamp01(fj - j);
        float suma = 0f, pesos = 0f;
        void Sumar(int a, int b, float w) { if (incluida[a, b] && w > 0f) { suma += suelo[a, b] * w; pesos += w; } }
        Sumar(i, j, (1 - u) * (1 - v)); Sumar(i + 1, j, u * (1 - v)); Sumar(i, j + 1, (1 - u) * v); Sumar(i + 1, j + 1, u * v);
        if (pesos > 0f) return suma / pesos;
        int ci = Mathf.Clamp(Mathf.RoundToInt(fi), 0, nx - 1), cj = Mathf.Clamp(Mathf.RoundToInt(fj), 0, nz - 1);
        return suelo[ci, cj];
    }

    private static Mesh MallaSuelo(int nx, int nz, float x0, float z0, bool[,] incluida, float[,] suelo)
    {
        var indice = new int[nx, nz];
        var vertices = new List<Vector3>(); var uvs = new List<Vector2>();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                indice[i, j] = -1;
                if (!incluida[i, j]) continue;
                indice[i, j] = vertices.Count;
                var v = new Vector3(x0 + i * Celda, suelo[i, j], z0 + j * Celda);
                vertices.Add(v);
                uvs.Add(new Vector2(v.x, v.z) * 0.125f);
            }

        var tris = new List<int>();
        for (int i = 0; i < nx - 1; i++)
            for (int j = 0; j < nz - 1; j++)
            {
                int a = indice[i, j], b = indice[i + 1, j], c = indice[i, j + 1], d = indice[i + 1, j + 1];
                if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                Triangulo(tris, vertices, a, c, d);
                Triangulo(tris, vertices, a, d, b);
            }

        var m = new Mesh { indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(vertices);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Triangulo del suelo mirando hacia arriba
    private static void Triangulo(List<int> tris, List<Vector3> v, int a, int b, int c)
    {
        Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (n.y < 0f) { int t = b; b = c; c = t; }
        tris.Add(a); tris.Add(b); tris.Add(c);
    }

    // ---------- Materiales ----------

    private static Material CrearMaterial(string nombre, string shader, Color color, bool instancing, Texture2D textura)
    {
        string ruta = Carpeta + "/" + nombre + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        bool nuevo = mat == null;
        if (nuevo) mat = new Material(Shader.Find(shader));
        mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        if (textura != null) mat.SetTexture("_BaseMap", textura);
        mat.enableInstancing = instancing;
        if (nuevo) AssetDatabase.CreateAsset(mat, ruta);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    // Tierra con pinocha: ruido que se repite sin costuras
    private static Texture2D TexturaSuelo()
    {
        string ruta = Carpeta + "/TexturaSuelo.png";
        const int n = 256;
        var rnd = new System.Random(5);
        var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        float[,] ruido = new float[n, n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) ruido[x, y] = (float)rnd.NextDouble();
        // Suavizado con vuelta: sin costuras al repetirse
        for (int pasada = 0; pasada < 2; pasada++)
        {
            var c = (float[,])ruido.Clone();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0f;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) s += c[(x + dx + n) % n, (y + dy + n) % n];
                    ruido[x, y] = s / 9f;
                }
        }
        var oscuro = new Color(0.10f, 0.085f, 0.065f);
        var verdoso = new Color(0.13f, 0.14f, 0.09f);
        var claro = new Color(0.19f, 0.16f, 0.11f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = ruido[x, y];
                float fino = (float)rnd.NextDouble();
                Color col = Color.Lerp(oscuro, verdoso, Mathf.SmoothStep(0f, 1f, (r - 0.35f) / 0.3f));
                if (fino > 0.93f) col = Color.Lerp(col, claro, 0.6f);   // agujas sueltas
                tex.SetPixel(x, y, col);
            }
        tex.Apply();
        File.WriteAllBytes(ruta, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(ruta);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.sRGBTexture = true;
        imp.maxTextureSize = 256;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }
}
