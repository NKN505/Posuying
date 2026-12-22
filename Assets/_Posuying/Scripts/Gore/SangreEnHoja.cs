using UnityEngine;

// La sangre que se queda en la hoja del machete. Una lamina transparente pegada a
// cada cara: cada corte la llena un poco mas y se va secando hasta desaparecer.
// Respeta la opcion "Sangre" del menu.
public class SangreEnHoja : MonoBehaviour
{
    private const float PorCorte = 0.4f, Segundos = 40f;

    private static Texture2D _manchas;
    private Material _material;
    private Renderer _lamina;
    private float _cantidad;

    public static void Manchar(Transform machete)
    {
        if (GameSettings.Gore <= 0) return;
        var sangre = machete.GetComponent<SangreEnHoja>();
        if (sangre == null) sangre = machete.gameObject.AddComponent<SangreEnHoja>();
        if (sangre._lamina == null && !sangre.Crear()) return;
        sangre._cantidad = Mathf.Min(1f, sangre._cantidad + PorCorte * (GameSettings.Gore == 1 ? 0.5f : 1f));
        sangre._ultima = Time.time;
        sangre.Pintar();
    }

    // El machete se apaga entre golpes: se seca por reloj y no por fotogramas
    private float _ultima;

    private void Update()
    {
        if (_lamina == null || _cantidad <= 0f) return;
        _cantidad = Mathf.Max(0f, _cantidad - (Time.time - _ultima) / Segundos);
        _ultima = Time.time;
        Pintar();
    }

    private void Pintar()
    {
        bool hay = _cantidad > 0.02f && GameSettings.Gore > 0;
        if (_lamina.enabled != hay) _lamina.enabled = hay;
        _material.SetColor("_BaseColor", new Color(0.32f, 0.012f, 0.01f, _cantidad));
    }

    private bool Crear()
    {
        var modelo = AjustesGore.Cargar().herida;       // ya es un material transparente que recibe luz
        if (modelo == null) return false;
        if (_manchas == null) _manchas = CrearManchas(64, 256);
        _material = new Material(modelo) { name = "Sangre en la hoja" };
        _material.SetTexture("_BaseMap", _manchas);
        // Sin relieve, pero sin tocar las opciones del shader: otra combinacion no
        // estaria en la build y saldria mal
        _material.SetTexture("_BumpMap", null);
        _material.SetFloat("_Smoothness", 0.75f);

        var go = new GameObject("Sangre");
        go.transform.SetParent(transform, false);
        go.layer = GetComponentInChildren<Renderer>(true).gameObject.layer;
        go.AddComponent<MeshFilter>().sharedMesh = Lamina();
        _lamina = go.AddComponent<MeshRenderer>();
        _lamina.sharedMaterial = _material;
        _lamina.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }

    // Sigue el perfil de la hoja (FuentesArte/Gore/crear_machete.py): altura, lomo y filo
    private static Mesh Lamina()
    {
        float[,] perfil = { { 0.13f, -0.019f, 0.022f }, { 0.22f, -0.020f, 0.026f }, { 0.36f, -0.021f, 0.035f },
                            { 0.45f, -0.020f, 0.040f }, { 0.50f, -0.012f, 0.034f }, { 0.53f, 0.002f, 0.018f } };
        int n = perfil.GetLength(0);
        var v = new Vector3[n * 4]; var nor = new Vector3[n * 4]; var uv = new Vector2[n * 4];
        var tri = new System.Collections.Generic.List<int>();
        for (int cara = 0; cara < 2; cara++)
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 2; k++)
                {
                    int j = cara * n * 2 + i * 2 + k;
                    float z = cara == 0 ? 0.0021f : -0.0021f;
                    v[j] = new Vector3(perfil[i, 1 + k], perfil[i, 0], z);
                    nor[j] = new Vector3(0f, 0f, Mathf.Sign(z));
                    uv[j] = new Vector2(cara == 0 ? k : 1 - k, (perfil[i, 0] - 0.13f) / 0.4f);
                }
        for (int cara = 0; cara < 2; cara++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = cara * n * 2 + i * 2, b = a + 1, c = a + 2, d = a + 3;
                tri.AddRange(cara == 0 ? new[] { a, b, c, b, d, c } : new[] { a, c, b, b, c, d });
            }
        var m = new Mesh { name = "Sangre en la hoja", vertices = v, normals = nor, uv = uv };
        m.SetTriangles(tri, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }

    // Manchas irregulares, mas cerradas hacia la punta, y gotas sueltas
    private static Texture2D CrearManchas(int ancho, int alto)
    {
        var tex = new Texture2D(ancho, alto, TextureFormat.RGBA32, true) { name = "Sangre en la hoja", wrapMode = TextureWrapMode.Clamp };
        var px = new Color[ancho * alto];
        for (int y = 0; y < alto; y++)
            for (int x = 0; x < ancho; x++)
            {
                float u = x / (float)ancho, w = y / (float)alto;
                float grande = Mathf.PerlinNoise(u * 3f + 7f, w * 7f + 3f);
                float fino = Mathf.PerlinNoise(u * 11f + 31f, w * 34f + 11f);
                float gotas = Mathf.PerlinNoise(u * 17f + 5f, w * 60f + 47f);
                float lleno = grande * 0.7f + fino * 0.3f + (w - 0.45f) * 0.45f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.56f, lleno));
                a = Mathf.Max(a, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 0.8f, gotas)));
                a *= Mathf.Clamp01(w * 8f);
                float tono = Mathf.Lerp(0.6f, 1f, fino);
                px[y * ancho + x] = new Color(tono, tono, tono, a * 0.95f);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
        if (_lamina != null) Destroy(_lamina.GetComponent<MeshFilter>().sharedMesh);
    }
}
