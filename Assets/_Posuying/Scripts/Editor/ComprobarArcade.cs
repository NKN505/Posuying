using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Repasa los bloques del Arcade como lo haria un jugador: que nada flote, que lo que se
// ve se pueda tocar y que no haya paredes invisibles. Pasarlo despues de "Generar todo".
//   Posuying > Arcade > Comprobar bloques  (resumen en la consola, detalle en Logs/ArcadeBloques.txt)
//
// Monta cada bloque dos veces: una tal cual (lo que se toca) y otra con colision exacta en
// todo lo que se dibuja (lo que se ve). Los mismos rayos en las dos tienen que dar lo mismo.
public static class ComprobarArcade
{
    public const string Informe = "Logs/ArcadeBloques.txt";
    private const string Carpeta = "Assets/_Posuying/Prefabs/Arcade/";

    private class Caso { public int n; public float peor, bajo = 99f, alto = -99f; public Vector3 donde; }

    private class Montaje
    {
        public Scene escena;
        public GameObject raiz;
        public PhysicsScene fisica;
        public void Quitar() => EditorSceneManager.ClosePreviewScene(escena);
    }

    [MenuItem("Posuying/Arcade/Comprobar bloques")]
    private static void Menu() => Debug.Log(Todo());

    public static string Todo(string filtro = "", int semillas = 40)
    {
        var detalle = new StringBuilder();
        var resumen = new StringBuilder("[Arcade] Bloques: atravesable (m2) | pared invisible (m2) | balas que pasan (%) | flota en llano (m) | flota en el mapa (m)\n");
        bool antes = Physics.queriesHitBackfaces;
        var apoyos = new Dictionary<string, List<Vector3>>();
        var linea = new Dictionary<string, string>();
        try
        {
            foreach (var b in Bloques(filtro)) linea[b.name] = Bloque(b, detalle, apoyos);
        }
        finally { Physics.queriesHitBackfaces = antes; }

        var peor = Planos(apoyos, semillas, detalle);
        foreach (var par in linea) resumen.AppendLine(par.Value + " | " + (peor.TryGetValue(par.Key, out var p) ? p : "no ha salido"));
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Informe, resumen + "\n" + detalle);
        return resumen.ToString();
    }

    /// <summary>Un solo bloque, aunque no este guardado (para probar la propia comprobacion).</summary>
    public static string Uno(BloqueArcade b)
    {
        var detalle = new StringBuilder();
        bool antes = Physics.queriesHitBackfaces;
        try { return Bloque(b, detalle, new Dictionary<string, List<Vector3>>()) + "\n" + detalle; }
        finally { Physics.queriesHitBackfaces = antes; }
    }

    public static IEnumerable<BloqueArcade> Bloques(string filtro) =>
        Directory.GetFiles(Carpeta, "Bloque_*.prefab").OrderBy(f => f).Where(f => f.Contains(filtro))
            .Select(f => AssetDatabase.LoadAssetAtPath<BloqueArcade>(f.Replace('\\', '/')));

    private static Montaje Montar(GameObject prefab, bool loQueSeVe)
    {
        var m = new Montaje { escena = EditorSceneManager.NewPreviewScene() };
        m.raiz = Object.Instantiate(prefab, new InstantiateParameters { scene = m.escena });
        if (loQueSeVe)
        {
            foreach (var c in m.raiz.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var f in m.raiz.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }
        m.fisica = m.escena.GetPhysicsScene();
        return m;
    }

    // El edificio u objeto (hijo directo del bloque) al que pertenece
    private static Transform Grupo(Transform t, Transform raiz)
    {
        while (t.parent != null && t.parent != raiz) t = t.parent;
        return t;
    }

    private static string Nombre(Collider c, Transform raiz)
    {
        var g = Grupo(c.transform, raiz);
        return g == c.transform ? g.name : g.name + "/" + c.name;
    }

    private static void Apuntar(Dictionary<string, Caso> d, string que, Vector3 donde, float cuanto)
    {
        if (!d.TryGetValue(que, out var c)) d[que] = c = new Caso();
        c.n++;
        c.bajo = Mathf.Min(c.bajo, donde.y); c.alto = Mathf.Max(c.alto, donde.y);
        if (cuanto > c.peor) { c.peor = cuanto; c.donde = donde; }
    }

    private static void Lista(StringBuilder sb, string titulo, Dictionary<string, Caso> d, int minimo)
    {
        foreach (var par in d.Where(p => p.Value.n >= minimo).OrderByDescending(p => p.Value.n).Take(12))
            sb.AppendLine("    " + titulo + " " + par.Key + ": " + par.Value.n + " rayos, alturas " + par.Value.bajo.ToString("0.0") + "-" + par.Value.alto.ToString("0.0") +
                          ", hasta " + (par.Value.peor > 90f ? "el infinito" : par.Value.peor.ToString("0.0") + " m") + ", p. ej. " + par.Value.donde.ToString("0.0"));
    }

    private static string Bloque(BloqueArcade b, StringBuilder sb, Dictionary<string, List<Vector3>> apoyos)
    {
        float mx = (b.doble ? PlanoArcade.Paso + PlanoArcade.Parcela : PlanoArcade.Parcela) * 0.5f, mz = PlanoArcade.Parcela * 0.5f;
        var toca = Montar(b.gameObject, false);
        var ve = Montar(b.gameObject, true);
        Physics.SyncTransforms();
        sb.AppendLine("== " + b.name + (b.doble ? " (doble)" : ""));

        // --- 1. Balas y miradas: desde fuera, desde arriba y desde los sitios por donde se anda ---
        var rayos = new List<Ray>();
        foreach (float y in new[] { 0.3f, 0.9f, 1.5f, 2.5f, 3.5f, 5f, 7f, 9f })
        {
            for (float x = -mx + 0.25f; x < mx; x += 0.5f) { rayos.Add(new Ray(new Vector3(x, y, -mz - 5f), Vector3.forward)); rayos.Add(new Ray(new Vector3(x, y, mz + 5f), Vector3.back)); }
            for (float z = -mz + 0.25f; z < mz; z += 0.5f) { rayos.Add(new Ray(new Vector3(-mx - 5f, y, z), Vector3.right)); rayos.Add(new Ray(new Vector3(mx + 5f, y, z), Vector3.left)); }
        }
        for (float x = -mx + 0.25f; x < mx; x += 0.5f) for (float z = -mz + 0.25f; z < mz; z += 0.5f) rayos.Add(new Ray(new Vector3(x, 30f, z), Vector3.down));
        foreach (var l in b.libres)
            foreach (float subir in new[] { -10f, 0f, 12f, 30f })
                for (int a = 0; a < 48; a++) rayos.Add(new Ray(l + Vector3.up * 1.5f, Quaternion.Euler(-subir, a * 7.5f, 0f) * Vector3.forward));

        const float Largo = 100f;
        var visto = new RaycastHit[rayos.Count];
        var hay = new bool[rayos.Count];
        Physics.queriesHitBackfaces = true;
        for (int i = 0; i < rayos.Count; i++) hay[i] = ve.fisica.Raycast(rayos[i].origin, rayos[i].direction, out visto[i], Largo);
        Physics.queriesHitBackfaces = false;
        var pasa = new Dictionary<string, Caso>();
        var invisible = new Dictionary<string, Caso>();
        int vistos = 0, pasan = 0;
        for (int i = 0; i < rayos.Count; i++)
        {
            bool da = toca.fisica.Raycast(rayos[i].origin, rayos[i].direction, out var h, Largo);
            if (hay[i]) vistos++;
            if (hay[i] && (!da || h.distance > visto[i].distance + 0.3f)) { pasan++; Apuntar(pasa, Nombre(visto[i].collider, ve.raiz.transform), visto[i].point, da ? h.distance - visto[i].distance : 99f); }
            if (da && (!hay[i] || visto[i].distance > h.distance + 0.4f)) Apuntar(invisible, Nombre(h.collider, toca.raiz.transform), h.point, hay[i] ? visto[i].distance - h.distance : 99f);
        }
        Lista(sb, "pasan las balas por", pasa, 6);
        Lista(sb, "pared invisible en", invisible, 6);

        // --- 2. Andar: donde cabe el jugador segun lo que se ve y segun lo que se toca ---
        const float Paso = 0.25f;
        var uno = new Collider[1];
        int nx = Mathf.RoundToInt(2f * mx / Paso), nz = Mathf.RoundToInt(2f * mz / Paso);
        var verLibre = new bool[nx, nz]; var tocaLibre = new bool[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 p = new Vector3((i + 0.5f) * Paso - mx, 0f, (j + 0.5f) * Paso - mz);
                Vector3 bajo = p + Vector3.up * 0.75f, alto = p + Vector3.up * 1.45f;
                verLibre[i, j] = ve.fisica.OverlapCapsule(bajo, alto, 0.3f, uno, ~0, QueryTriggerInteraction.Ignore) == 0;
                tocaLibre[i, j] = toca.fisica.OverlapCapsule(bajo, alto, 0.3f, uno, ~0, QueryTriggerInteraction.Ignore) == 0;
            }
        var verLlega = Llega(verLibre, nx, nz);
        var tocaLlega = Llega(tocaLibre, nx, nz);
        float atraviesa = 0f, tapado = 0f;
        var dondeAtraviesa = new Dictionary<string, Caso>(); var dondeTapado = new Dictionary<string, Caso>();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (tocaLlega[i, j] == verLlega[i, j]) continue;
                Vector3 p = new Vector3((i + 0.5f) * Paso - mx, 0.75f, (j + 0.5f) * Paso - mz);
                if (tocaLlega[i, j]) { atraviesa += Paso * Paso; Apuntar(dondeAtraviesa, Cerca(ve, p), p, 1f); }
                else { tapado += Paso * Paso; Apuntar(dondeTapado, Cerca(toca, p), p, 1f); }
            }
        foreach (var par in dondeAtraviesa.OrderByDescending(x => x.Value.n).Take(8)) if (par.Value.n * Paso * Paso > 0.3f) sb.AppendLine("    se anda por dentro de " + par.Key + ": " + (par.Value.n * Paso * Paso).ToString("0.0") + " m2, p. ej. " + par.Value.donde.ToString("0.0"));
        foreach (var par in dondeTapado.OrderByDescending(x => x.Value.n).Take(8)) if (par.Value.n * Paso * Paso > 0.3f) sb.AppendLine("    no deja pasar sin verse " + par.Key + ": " + (par.Value.n * Paso * Paso).ToString("0.0") + " m2, p. ej. " + par.Value.donde.ToString("0.0"));

        // --- 3. Flotar: a que altura empieza cada columna de cada edificio ---
        var bases = new List<Vector3>();
        var golpes = new RaycastHit[64];
        float flota = 0f;
        Physics.queriesHitBackfaces = true;
        var lows = new Dictionary<Transform, float[,]>();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 p = new Vector3((i + 0.5f) * Paso - mx, -6f, (j + 0.5f) * Paso - mz);
                int n = ve.fisica.Raycast(p, Vector3.up, golpes, 9f);
                for (int k = 0; k < n; k++)
                {
                    var g = Grupo(golpes[k].collider.transform, ve.raiz.transform);
                    if (g.name == "Oscuro") continue;
                    if (!lows.TryGetValue(g, out var m)) { lows[g] = m = new float[nx, nz]; for (int a = 0; a < nx; a++) for (int c = 0; c < nz; c++) m[a, c] = 99f; }
                    m[i, j] = Mathf.Min(m[i, j], golpes[k].point.y);
                }
            }
        Physics.queriesHitBackfaces = false;
        foreach (var par in lows)
        {
            bool edificio = GenerarArcade.EsEdificio(par.Key.name);
            float minimo = 99f;
            int borde = 0, alAire = 0; float peorAire = 0f; Vector3 dondeAire = Vector3.zero;
            float x0 = 99f, x1 = -99f, z0 = 99f, z1 = -99f;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float y = par.Value[i, j];
                    if (y > 2f) continue;
                    minimo = Mathf.Min(minimo, y);
                    Vector3 p = new Vector3((i + 0.5f) * Paso - mx, y, (j + 0.5f) * Paso - mz);
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                    bases.Add(p);
                    if (!edificio) continue;
                    bool fuera = i == 0 || j == 0 || i == nx - 1 || j == nz - 1 || par.Value[i - 1, j] > 2f || par.Value[i + 1, j] > 2f || par.Value[i, j - 1] > 2f || par.Value[i, j + 1] > 2f;
                    if (!fuera) continue;
                    borde++;
                    if (y > 0.05f && !Apoyado(par.Value, i, j, nx, nz, Mathf.RoundToInt(1.6f / Paso))) { alAire++; if (y > peorAire) { peorAire = y; dondeAire = p; } }
                }
            if (edificio)
            {
                sb.AppendLine("    " + par.Key.name + ": planta x " + x0.ToString("0.0") + ".." + x1.ToString("0.0") + ", z " + z0.ToString("0.0") + ".." + z1.ToString("0.0") + ", mas bajo " + minimo.ToString("0.00") +
                              ", contorno al aire " + (borde > 0 ? 100 * alAire / borde : 0) + "% (hasta " + peorAire.ToString("0.00") + " en " + dondeAire.ToString("0.0") + ")");
                foreach (var r in par.Key.GetComponentsInChildren<MeshRenderer>())
                    sb.AppendLine("        " + r.name + ": y " + r.bounds.min.y.ToString("0.00") + ".." + r.bounds.max.y.ToString("0.00") + ", " + r.bounds.size.x.ToString("0.0") + "x" + r.bounds.size.z.ToString("0.0"));
                if (alAire >= 8) flota = Mathf.Max(flota, peorAire);
            }
            else if (minimo < 90f && par.Key.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y) > 0.05f)
            {
                // Apilado: tiene que tener algo justo debajo
                float hueco = 99f;
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                        if (par.Value[i, j] < minimo + 0.05f)
                        {
                            Vector3 p = new Vector3((i + 0.5f) * Paso - mx, par.Value[i, j] - 0.01f, (j + 0.5f) * Paso - mz);
                            int n = ve.fisica.Raycast(p + Vector3.up * 0.05f, Vector3.down, golpes, 9f);
                            float d = p.y;
                            for (int k = 0; k < n; k++) if (Grupo(golpes[k].collider.transform, ve.raiz.transform) != par.Key) d = Mathf.Min(d, golpes[k].distance - 0.05f);
                            hueco = Mathf.Min(hueco, d);
                        }
                if (hueco > 0.06f && hueco < 90f) sb.AppendLine("    apilado al aire: " + par.Key.name + " a " + minimo.ToString("0.00") + " m, le falta " + hueco.ToString("0.00"));
            }
        }
        apoyos[b.name] = bases;

        toca.Quitar(); ve.Quitar();
        return b.name.Substring(7).PadRight(20) + " " + atraviesa.ToString("0.0").PadLeft(6) + " | " + tapado.ToString("0.0").PadLeft(6) + " | " + (vistos > 0 ? 100f * pasan / vistos : 0f).ToString("0.0").PadLeft(5) + " | " + flota.ToString("0.00");
    }

    // Un alero o el larguero de una puerta no flotan: al lado hay algo del mismo edificio que llega al suelo
    private static bool Apoyado(float[,] bajo, int i, int j, int nx, int nz, int r)
    {
        for (int a = Mathf.Max(0, i - r); a <= Mathf.Min(nx - 1, i + r); a++)
            for (int b = Mathf.Max(0, j - r); b <= Mathf.Min(nz - 1, j + r); b++)
                if (bajo[a, b] < 0.05f) return true;
        return false;
    }

    private static string Cerca(Montaje m, Vector3 p)
    {
        for (float r = 0.35f; r < 4f; r += 0.4f)
        {
            var c = new Collider[1];
            if (m.fisica.OverlapSphere(p, r, c, ~0, QueryTriggerInteraction.Ignore) > 0) return Nombre(c[0], m.raiz.transform);
        }
        return "?";
    }

    // A donde se llega andando desde el borde del bloque
    private static bool[,] Llega(bool[,] libre, int nx, int nz)
    {
        var r = new bool[nx, nz];
        var cola = new Queue<int>();
        void Meter(int i, int j) { if (i < 0 || j < 0 || i >= nx || j >= nz || r[i, j] || !libre[i, j]) return; r[i, j] = true; cola.Enqueue(i * nz + j); }
        for (int i = 0; i < nx; i++) { Meter(i, 0); Meter(i, nz - 1); }
        for (int j = 0; j < nz; j++) { Meter(0, j); Meter(nx - 1, j); }
        while (cola.Count > 0) { int k = cola.Dequeue(), i = k / nz, j = k % nz; Meter(i + 1, j); Meter(i - 1, j); Meter(i, j + 1); Meter(i, j - 1); }
        return r;
    }

    // --- 4. En mapas de verdad: la parcela solo es llana en el centro, lo de fuera cuelga ---
    private static Dictionary<string, string> Planos(Dictionary<string, List<Vector3>> apoyos, int semillas, StringBuilder sb)
    {
        var peor = new Dictionary<string, float>(); var dentro = new Dictionary<string, float>();
        var veces = new Dictionary<string, int>(); var malas = new Dictionary<string, int>();
        var bloques = PaletaArcade.Cargar().bloques;
        for (int nivel = 1; nivel <= 3; nivel++)
            for (int s = 1; s <= semillas; s++)
            {
                var plano = new PlanoArcade(s * 101, nivel, bloques, 4);
                foreach (var solar in plano.solares)
                {
                    if (solar.bloque == null || !apoyos.TryGetValue(solar.bloque.name, out var puntos)) continue;
                    float flota = 0f, tapa = 0f;
                    foreach (var a in puntos)
                    {
                        Vector3 m = solar.AMapa(new Vector3(a.x, 0f, a.z));
                        float suelo = Malla(plano, m.x, m.z);
                        if (a.y < 0.3f) flota = Mathf.Max(flota, solar.altura + Mathf.Min(0f, a.y) - suelo);
                        tapa = Mathf.Max(tapa, suelo - solar.altura);
                    }
                    string k = solar.bloque.name;
                    peor.TryGetValue(k, out float p); peor[k] = Mathf.Max(p, flota);
                    dentro.TryGetValue(k, out float d); dentro[k] = Mathf.Max(d, tapa);
                    veces.TryGetValue(k, out int v); veces[k] = v + 1;
                    malas.TryGetValue(k, out int x); malas[k] = x + (flota > 0.3f ? 1 : 0);
                }
            }
        return peor.ToDictionary(p => p.Key, p => p.Value.ToString("0.0") + " (en " + malas[p.Key] + " de " + veces[p.Key] + "); la ladera se le mete " + dentro[p.Key].ToString("0.0"));
    }

    // La altura del suelo tal como se dibuja: malla de 1 m, no la formula
    private static float Malla(PlanoArcade p, float x, float z)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
        float u = x - i, v = z - j;
        return u + v <= 1f
            ? p.Altura(i, j) * (1f - u - v) + p.Altura(i + 1, j) * u + p.Altura(i, j + 1) * v
            : p.Altura(i + 1, j + 1) * (u + v - 1f) + p.Altura(i, j + 1) * (1f - u) + p.Altura(i + 1, j) * (1f - v);
    }

    // ---------- Fotos ----------

    /// <summary>Cada bloque sobre una parcela con las cuatro calles 'desnivel' metros mas abajo, desde varias esquinas.</summary>
    public static void Fotos(string carpeta, string filtro = "", float desnivel = 4f)
    {
        Directory.CreateDirectory(carpeta);
        foreach (var b in Bloques(filtro))
        {
            float mx = (b.doble ? PlanoArcade.Paso + PlanoArcade.Parcela : PlanoArcade.Parcela) * 0.5f, mz = PlanoArcade.Parcela * 0.5f;
            var u = new PreviewRenderUtility();
            try
            {
                var go = (GameObject)Object.Instantiate(b.gameObject);
                foreach (var l in go.GetComponentsInChildren<Light>()) l.enabled = false;
                u.AddSingleGO(go);
                u.AddSingleGO(Parcela(mx, mz, desnivel));
                u.lights[0].intensity = 1.6f; u.lights[0].transform.rotation = Quaternion.Euler(38f, 35f, 0f); u.lights[0].color = Color.white;
                u.lights[1].intensity = 0.7f; u.lights[1].transform.rotation = Quaternion.Euler(20f, 215f, 0f);
                u.ambientColor = new Color(0.45f, 0.47f, 0.5f);
                u.camera.fieldOfView = 55f; u.camera.nearClipPlane = 0.1f; u.camera.farClipPlane = 300f;
                u.camera.clearFlags = CameraClearFlags.SolidColor; u.camera.backgroundColor = new Color(0.62f, 0.68f, 0.75f);
                for (int k = 0; k < 6; k++)
                {
                    // 0-3: de lejos, desde la calle y desde lo alto. 4 y 5: a pie, dentro de la parcela
                    float sx = k == 0 || k == 3 || k == 4 ? 1f : -1f, sz = k < 2 || k == 4 ? 1f : -1f;
                    Vector3 ojo = new Vector3(sx * (mx * 0.9f + 7f), k % 2 == 0 ? 1.2f - desnivel * 0.5f : 9f, sz * (mz + 13f));
                    if (k >= 4) ojo = new Vector3(sx * (mx - 3f) * (b.doble ? 0.75f : 1f), 1.7f, sz * (mz - 3f));
                    u.camera.transform.position = ojo;
                    u.camera.transform.LookAt(new Vector3(b.doble ? sx * mx * 0.25f : 0f, 1.5f, 0f));
                    u.BeginStaticPreview(new Rect(0, 0, 960, 540));
                    u.Render(true);
                    var t = u.EndStaticPreview();
                    File.WriteAllBytes(carpeta + "/" + b.name.Substring(7) + "_" + k + ".jpg", t.EncodeToJPG(85));
                    Object.DestroyImmediate(t);
                }
            }
            finally { u.Cleanup(); }
        }
    }

    // Una meseta llana con los taludes del Arcade alrededor
    private static GameObject Parcela(float mx, float mz, float desnivel)
    {
        var go = new GameObject("Parcela");
        var v = new List<Vector3>(); var t = new List<int>();
        void Cara(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int n = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); }
        float ix = mx - 3f, iz = mz - 3f, lejos = 60f;
        Cara(new Vector3(-ix, 0, -iz), new Vector3(-ix, 0, iz), new Vector3(ix, 0, iz), new Vector3(ix, 0, -iz));
        Cara(new Vector3(-ix, 0, iz), new Vector3(-mx, -desnivel, mz), new Vector3(mx, -desnivel, mz), new Vector3(ix, 0, iz));
        Cara(new Vector3(ix, 0, -iz), new Vector3(mx, -desnivel, -mz), new Vector3(-mx, -desnivel, -mz), new Vector3(-ix, 0, -iz));
        Cara(new Vector3(ix, 0, iz), new Vector3(mx, -desnivel, mz), new Vector3(mx, -desnivel, -mz), new Vector3(ix, 0, -iz));
        Cara(new Vector3(-ix, 0, -iz), new Vector3(-mx, -desnivel, -mz), new Vector3(-mx, -desnivel, mz), new Vector3(-ix, 0, iz));
        Cara(new Vector3(-mx - lejos, -desnivel - 0.02f, -mz - lejos), new Vector3(-mx - lejos, -desnivel - 0.02f, mz + lejos), new Vector3(mx + lejos, -desnivel - 0.02f, mz + lejos), new Vector3(mx + lejos, -desnivel - 0.02f, -mz - lejos));
        var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.color = new Color(0.36f, 0.4f, 0.3f); mat.SetFloat("_Smoothness", 0f);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }
}
