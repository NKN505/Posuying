using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Aspecto PROVISIONAL de lo que no es el mapa: enemigos, jugadores, armas y objetos.
//
//   - BORDE: un filo de luz de luna que los separa del fondo, solo a cielo abierto y
//     de cerca. Es un pase aparte que se mete en la camara mientras se juega: ni los
//     materiales ni la configuracion de URP cambian.
//   - COLORES: los materiales que desentonan se cambian al aparecer por su version
//     apagada (lista "sustitutos" de AjustesAspecto). Los originales no se tocan.
//
// Lo crea AspectoVisual.
public class AspectoPersonajes : MonoBehaviour
{
    // Capa de dibujado propia; la 2 ya es la de los brazos y armas en primera persona (Flashlight)
    private const uint CapaBorde = 1u << 6, CapaManos = 1u << 2;
    private static readonly int IdColor = Shader.PropertyToID("_BordeColor");
    private static readonly int IdLejos = Shader.PropertyToID("_BordeLejos");

    public AjustesAspecto ajustes;
    /// <summary>Lo pone AspectoVisual: escena de juego y con las alturas ya medidas.</summary>
    [System.NonSerialized] public bool borde, colores;

    private Material _material;
    private Pase _pase;
    private float _siguiente;
    private bool _coloresPuestos;
    private readonly Dictionary<int, int> _vistos = new Dictionary<int, int>();
    private readonly Dictionary<Material, Material> _cambio = new Dictionary<Material, Material>();

    void OnEnable() { RenderPipelineManager.beginCameraRendering += AntesDePintar; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= AntesDePintar; }
    void OnDestroy() { if (_material != null) Destroy(_material); }

    // ---------- El borde ----------

    private void AntesDePintar(ScriptableRenderContext _, Camera camara)
    {
        if (!borde || ajustes.borde <= 0f || camara.cameraType != CameraType.Game || Plataforma.Tactil) return;
        if (_material == null)
        {
            var shader = Resources.Load<Shader>("Aspecto/BordeLuz");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            _material = new Material(shader);
            _pase = new Pase(_material);
        }
        Color c = ajustes.colorBorde.linear * ajustes.borde;
        c.a = ajustes.finuraBorde;
        _material.SetVector(IdColor, c);
        _material.SetVector(IdLejos, new Vector4(ajustes.alcanceBorde * 0.4f, ajustes.alcanceBorde, 0f, 0f));
        var datos = camara.GetUniversalAdditionalCameraData();
        if (datos != null && datos.scriptableRenderer != null) datos.scriptableRenderer.EnqueuePass(_pase);
    }

    private class Pase : ScriptableRenderPass
    {
        private static readonly List<ShaderTagId> Luces = new List<ShaderTagId>
            { new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"), new ShaderTagId("SRPDefaultUnlit") };
        private readonly Material _material;

        private class Datos { public RendererListHandle lista; }

        public Pase(Material material)
        {
            _material = material;
            renderPassEvent = RenderPassEvent.AfterRenderingOpaques;    // antes que la bruma, que tambien lo tapa
        }

        public override void RecordRenderGraph(RenderGraph grafo, ContextContainer datos)
        {
            var recursos = datos.Get<UniversalResourceData>();
            var escena = datos.Get<UniversalRenderingData>();
            var camara = datos.Get<UniversalCameraData>();
            var dibujo = RenderingUtils.CreateDrawingSettings(Luces, escena, camara, datos.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
            dibujo.overrideMaterial = _material;
            dibujo.perObjectData = PerObjectData.None;
            var filtro = new FilteringSettings(RenderQueueRange.opaque, camara.camera.cullingMask, CapaBorde | CapaManos);

            using (var pase = grafo.AddRasterRenderPass<Datos>("Borde de luz", out var d))
            {
                d.lista = grafo.CreateRendererList(new RendererListParams(escena.cullResults, dibujo, filtro));
                pase.UseRendererList(d.lista);
                pase.SetRenderAttachment(recursos.activeColorTexture, 0, AccessFlags.Write);
                pase.SetRenderAttachmentDepth(recursos.activeDepthTexture, AccessFlags.Read);
                pase.SetRenderFunc((Datos x, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(x.lista));
            }
        }
    }

    // ---------- A quien ----------

    void Update()
    {
        if (Time.time < _siguiente) return;
        _siguiente = Time.time + 0.5f;

        if (colores != _coloresPuestos)
        {
            _coloresPuestos = colores;
            _vistos.Clear();
            _cambio.Clear();
            foreach (var s in ajustes.sustitutos)
                if (s.original != null && s.sustituto != null)
                    _cambio[colores ? s.original : s.sustituto] = colores ? s.sustituto : s.original;
        }
        if (!borde && !colores && _vistos.Count == 0 && _cambio.Count == 0) return;
        if (_vistos.Count > 2000) _vistos.Clear();

        foreach (var e in EnemyBehaviour.All) Marcar(e, true);
        foreach (var j in NetworkPlayer.AllPlayers) Marcar(j, false);
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None)) Marcar(o, false);
        foreach (var o in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None)) Marcar(o, false);
    }

    // Tres repasos a cada uno: el aspecto al azar de los enemigos y el arma de los
    // jugadores llegan un poco despues que ellos
    private void Marcar(Component quien, bool cambiar)
    {
        if (quien == null) return;
        int id = quien.GetInstanceID(), veces;
        _vistos.TryGetValue(id, out veces);
        if (veces >= 3) return;
        _vistos[id] = veces + 1;

        foreach (var r in quien.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (r.GetComponentInParent<Camera>(true) == null) r.renderingLayerMask |= CapaBorde;
            if (!cambiar || _cambio.Count == 0) continue;

            var mats = r.sharedMaterials;
            bool alguno = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material otro;
                if (mats[i] == null || !_cambio.TryGetValue(mats[i], out otro)) continue;
                mats[i] = otro;
                alguno = true;
            }
            if (alguno) r.sharedMaterials = mats;
        }
    }
}
