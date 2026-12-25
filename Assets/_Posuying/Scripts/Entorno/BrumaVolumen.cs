using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// La bruma volumetrica: el pase que recorre el aire de cada pixel (el sombreador es
// Resources/Bruma/BrumaVolumen). La maneja Bruma.cs, que decide cuanta hay y de que color.
//
// Se mete en la camara mientras se juega, asi que no hay que tocar la configuracion de
// URP ni depende del posprocesado. En cada fotograma:
//   1. Antes de dibujar lo opaco se pone a cero la niebla de Unity: la distancia ya la
//      tapa el volumen, y con las dos saldria doble.
//   2. Con todo lo opaco dibujado, se calcula el aire y se pone encima.
//   3. La niebla de Unity vuelve para lo transparente (humo, sangre, cristales), que se
//      dibuja despues y no deja profundidad.
public class BrumaVolumen
{
    /// <summary>Lo que cambia en cada fotograma.</summary>
    public struct Momento
    {
        public float visibilidad;   // metros a los que ya no se distingue nada
        public float alcance;       // hasta donde se calcula
        public float suelo;         // altura del suelo que pisa quien mira
        public Color color;
        public bool plato;          // plato de la sala de espera: sin luna ni cielo, y bancos suaves
        public bool alturas;        // hay mapa de alturas (AspectoVisual): sabe que esta bajo techo
        public int calidad;         // 1 a 3
    }

    // A la distancia de visibilidad solo llega e^-4 (el 2 %) del color de las cosas
    private const float Tapado = 4f;

    private static readonly int IdBruma = Shader.PropertyToID("_Bruma"), IdColor = Shader.PropertyToID("_BrumaColor"),
        IdCielo = Shader.PropertyToID("_BrumaCielo"), IdTamano = Shader.PropertyToID("_BrumaTamano"),
        IdPasos = Shader.PropertyToID("_BrumaPasos"), IdAltura = Shader.PropertyToID("_BrumaAltura"),
        IdBancos = Shader.PropertyToID("_BrumaBancos"), IdViento = Shader.PropertyToID("_BrumaViento"),
        IdViento2 = Shader.PropertyToID("_BrumaViento2"), IdLuna = Shader.PropertyToID("_BrumaLuna"),
        IdDentro = Shader.PropertyToID("_BrumaDentro"), IdFocos = Shader.PropertyToID("_BrumaFocos"),
        IdLuces = Shader.PropertyToID("_BrumaLuces"), IdRadios = Shader.PropertyToID("_BrumaRadios"),
        IdCuantas = Shader.PropertyToID("_BrumaCuantasLuces"), IdRuido = Shader.PropertyToID("_BrumaRuido"),
        IdFondo = Shader.PropertyToID("_BrumaFondo"), IdDistancia = Shader.PropertyToID("_BrumaDistancia"),
        IdAire = Shader.PropertyToID("_BrumaAire"), IdPaso = Shader.PropertyToID("_BrumaPaso"),
        IdNiebla = Shader.PropertyToID("unity_FogParams");

    private readonly AjustesBruma _ajustes;
    private readonly Material _material;
    private readonly Texture3D _ruido;
    private readonly PaseSinNiebla _antes;
    private readonly PaseBruma _pase;
    private Vector3 _recorrido;     // lo que ha andado el viento
    private bool _lista;

    /// <summary>Esta maquina puede con ella (si no, se queda la niebla normal).</summary>
    public bool Disponible => _material != null;

    public BrumaVolumen(AjustesBruma ajustes)
    {
        _ajustes = ajustes;
        var shader = Resources.Load<Shader>("Bruma/BrumaVolumen");
        if (shader == null || !shader.isSupported || !SystemInfo.supports3DTextures)
        {
            Debug.LogWarning("[Bruma] Esta grafica no puede con la bruma volumetrica: se queda la niebla normal");
            return;
        }
        _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _ruido = RuidoBruma.Crear();
        _material.SetTexture(IdRuido, _ruido);
        _antes = new PaseSinNiebla();
        _pase = new PaseBruma(ajustes, _material);
    }

    public void Soltar()
    {
        if (_material != null) Object.Destroy(_material);
        if (_ruido != null) Object.Destroy(_ruido);
    }

    /// <summary>Una vez por fotograma, antes de pintar.</summary>
    public void Preparar(Momento m)
    {
        var a = _ajustes;
        _recorrido += a.viento * Time.deltaTime;
        float cerca = Mathf.Clamp01(a.cerca), v = Mathf.Max(1f, m.visibilidad);
        _material.SetVector(IdBruma, new Vector4(Tapado * cerca / v, 2f * Tapado * (1f - cerca) / (v * v), m.alcance, Time.frameCount % 64));
        _material.SetVector(IdColor, m.color.linear);

        Color cielo = m.plato ? m.color.linear : a.cielo.linear;
        cielo.a = m.plato ? 0f : a.brilloLuna;
        _material.SetVector(IdCielo, cielo);

        _material.SetVector(IdAltura, new Vector4(m.suelo, 1f / Mathf.Max(0.5f, a.altura), m.plato ? a.rasDeSuelo * 0.5f : a.rasDeSuelo, 1f / Mathf.Max(0.05f, a.grosorRas)));
        _material.SetVector(IdBancos, new Vector4(1f / a.tamanoBancos, 1f / a.tamanoJirones, m.plato ? a.contraste * 0.5f : a.contraste, a.jirones));
        _material.SetVector(IdViento, Vuelta(_recorrido / a.tamanoBancos));
        // Los jirones, mas deprisa y algo cruzados: los bancos cambian de forma al andar
        _material.SetVector(IdViento2, Vuelta(new Vector3(_recorrido.x * 1.7f - _recorrido.z * 0.5f, _recorrido.y + _recorrido.x * 0.25f, _recorrido.z * 1.7f + _recorrido.x * 0.5f) / a.tamanoJirones));
        _material.SetVector(IdLuna, new Vector4(m.plato ? 0f : a.luzDeLuna, a.concentracionLuna, m.plato ? 0f : a.relieve, 0f));
        _material.SetVector(IdDentro, new Vector4(a.brumaDentro, a.luzDentro, m.alturas && !m.plato ? 1f : 0f, 0f));
        _material.SetVector(IdFocos, new Vector4(m.plato ? a.concentracionPlato : a.concentracion, Tapado * 0.35f / v, 0f, 0f));
        _pase.brillo = m.plato ? a.brilloPlato : 1f;
        _material.SetFloat(IdPasos, m.calidad <= 1 ? a.pasos.x : m.calidad == 2 ? a.pasos.y : a.pasos.z);
        if (m.calidad >= 2) _material.EnableKeyword("_JIRONES"); else _material.DisableKeyword("_JIRONES");
        _pase.suavizados = m.calidad >= 3 ? 2 : 1;

        // Lo que Unity pondria para su niebla exponencial al cuadrado
        float d = RenderSettings.fogDensity;
        _pase.niebla = new Vector4(d / Mathf.Sqrt(Mathf.Log(2f)), d / Mathf.Log(2f), 0f, 1f);
        _lista = true;
    }

    // El ruido se repite: quedarse con los decimales evita perder precision tras horas de viento
    private static Vector4 Vuelta(Vector3 v) => new Vector4(-Mathf.Repeat(v.x, 1f), -Mathf.Repeat(v.y, 1f), -Mathf.Repeat(v.z, 1f), 0f);

    /// <summary>En "beginCameraRendering", para las camaras que llevan bruma.</summary>
    public void Pintar(Camera camara)
    {
        if (!_lista) return;
        var datos = camara.GetUniversalAdditionalCameraData();
        if (datos == null || datos.renderType != CameraRenderType.Base || datos.scriptableRenderer == null) return;
        datos.scriptableRenderer.EnqueuePass(_antes);
        datos.scriptableRenderer.EnqueuePass(_pase);
    }

    // ---------- Quitar la niebla de Unity de lo opaco ----------

    private class PaseSinNiebla : ScriptableRenderPass
    {
        private class Nada { }

        public PaseSinNiebla()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph grafo, ContextContainer datos)
        {
            using (var pase = grafo.AddRasterRenderPass<Nada>("Bruma: sin niebla de Unity", out _))
            {
                pase.AllowPassCulling(false);
                pase.AllowGlobalStateModification(true);
                pase.SetRenderFunc((Nada _, RasterGraphContext c) => c.cmd.SetGlobalVector(IdNiebla, Vector4.zero));
            }
        }
    }

    // ---------- La bruma ----------

    private class PaseBruma : ScriptableRenderPass
    {
        private const int Distancia = 0, Aire = 1, Suavizar = 2, Componer = 3;     // los del sombreador

        public int suavizados = 1;
        public float brillo = 1f;
        public Vector4 niebla;

        private readonly AjustesBruma _ajustes;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _bloque = new MaterialPropertyBlock();
        private readonly float[] _brillos = new float[UniversalRenderPipeline.maxVisibleAdditionalLights];
        private readonly float[] _radios = new float[UniversalRenderPipeline.maxVisibleAdditionalLights];

        private class Datos
        {
            public Material material;
            public MaterialPropertyBlock bloque;
            public int pase;
            public TextureHandle fondo, distancia, aire;
            public Vector4 paso, niebla;
        }

        public PaseBruma(AjustesBruma ajustes, Material material)
        {
            _ajustes = ajustes;
            _material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;     // hay que leer la profundidad de la camara
        }

        public override void RecordRenderGraph(RenderGraph grafo, ContextContainer datos)
        {
            var r = datos.Get<UniversalResourceData>();
            var camara = datos.Get<UniversalCameraData>();
            int ancho = camara.cameraTargetDescriptor.width, alto = camara.cameraTargetDescriptor.height;
            int w = Mathf.Max(1, (ancho + 1) / 2), h = Mathf.Max(1, (alto + 1) / 2);
            _material.SetVector(IdTamano, new Vector4(w, h, ancho, alto));
            Luces(datos.Get<UniversalLightData>(), camara.camera.transform);

            var forma = new TextureDesc(w, h) { colorFormat = GraphicsFormat.R32_SFloat, name = "Bruma: distancia" };
            TextureHandle distancia = grafo.CreateTexture(forma);
            forma.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            forma.name = "Bruma: aire";
            TextureHandle aire = grafo.CreateTexture(forma);
            forma.name = "Bruma: aire (2)";
            TextureHandle otra = grafo.CreateTexture(forma);

            TextureHandle fondo = r.activeDepthTexture, nada = TextureHandle.nullHandle;
            Pasar(grafo, "Bruma: distancia", Distancia, distancia, fondo, nada, nada, Vector4.zero, null);
            Pasar(grafo, "Bruma: aire", Aire, aire, nada, distancia, nada, Vector4.zero, r);
            for (int i = 0; i < suavizados; i++)
            {
                Pasar(grafo, "Bruma: suavizar a lo ancho", Suavizar, otra, nada, distancia, aire, new Vector4(1f, 0f, 0f, 0f), null);
                Pasar(grafo, "Bruma: suavizar a lo alto", Suavizar, aire, nada, distancia, otra, new Vector4(0f, 1f, 0f, 0f), null);
            }
            Pasar(grafo, "Bruma: componer", Componer, r.activeColorTexture, fondo, distancia, aire, Vector4.zero, null);
        }

        private void Pasar(RenderGraph grafo, string nombre, int pase, TextureHandle destino, TextureHandle fondo,
                           TextureHandle distancia, TextureHandle aire, Vector4 paso, UniversalResourceData sombras)
        {
            using (var b = grafo.AddRasterRenderPass<Datos>(nombre, out var d))
            {
                d.material = _material; d.bloque = _bloque; d.pase = pase;
                d.fondo = fondo; d.distancia = distancia; d.aire = aire;
                d.paso = paso; d.niebla = niebla;
                if (fondo.IsValid()) b.UseTexture(fondo);
                if (distancia.IsValid()) b.UseTexture(distancia);
                if (aire.IsValid()) b.UseTexture(aire);
                if (sombras != null)
                {
                    if (sombras.mainShadowsTexture.IsValid()) b.UseTexture(sombras.mainShadowsTexture);
                    if (sombras.additionalShadowsTexture.IsValid()) b.UseTexture(sombras.additionalShadowsTexture);
                }
                b.SetRenderAttachment(destino, 0, pase == Componer ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                if (pase == Componer) { b.AllowPassCulling(false); b.AllowGlobalStateModification(true); }
                b.SetRenderFunc((Datos x, RasterGraphContext c) => Dibujar(x, c.cmd));
            }
        }

        private static void Dibujar(Datos x, RasterCommandBuffer cmd)
        {
            x.bloque.Clear();
            if (x.fondo.IsValid()) x.bloque.SetTexture(IdFondo, (RenderTexture)x.fondo, RenderTextureSubElement.Depth);
            if (x.distancia.IsValid()) x.bloque.SetTexture(IdDistancia, x.distancia);
            if (x.aire.IsValid()) x.bloque.SetTexture(IdAire, x.aire);
            x.bloque.SetVector(IdPaso, x.paso);
            cmd.DrawProcedural(Matrix4x4.identity, x.material, x.pase, MeshTopology.Triangles, 3, 1, x.bloque);
            if (x.pase == Componer) cmd.SetGlobalVector(IdNiebla, x.niebla);     // para lo transparente
        }

        // Cuanto se ve en el aire cada luz, en el mismo orden en que las guarda URP
        private void Luces(UniversalLightData datos, Transform camara)
        {
            var visibles = datos.visibleLights;
            int n = 0;
            for (int i = 0; i < visibles.Length && n < _brillos.Length; i++)
            {
                if (i == datos.mainLightIndex) continue;
                Light luz = visibles[i].light;
                float brillo = 0f, radio = 0.3f;
                if (luz != null && (luz.type == LightType.Spot || luz.type == LightType.Point))
                {
                    bool foco = luz.type == LightType.Spot;
                    brillo = foco ? _ajustes.brilloFocos : _ajustes.brilloPuntuales;
                    if (foco) radio = 1f;
                    if (luz.TryGetComponent(out AjusteLuzBruma ajuste)) brillo *= ajuste.dispersion;
                    // La linterna de quien mira: la luz arranca en los ojos y llenaria la pantalla de blanco
                    if (foco && luz.transform.IsChildOf(camara)) { brillo *= _ajustes.linternaPropia; radio = 4f; }
                }
                _brillos[n] = brillo * this.brillo;
                _radios[n] = radio;
                n++;
            }
            _material.SetFloatArray(IdLuces, _brillos);
            _material.SetFloatArray(IdRadios, _radios);
            _material.SetInteger(IdCuantas, n);
        }
    }
}
