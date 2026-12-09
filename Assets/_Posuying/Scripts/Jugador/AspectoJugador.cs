using Unity.Netcode;
using UnityEngine;

// El aspecto de cada jugador: traje, color del uniforme y accesorios. Lo elige su
// dueno en la taquilla de la sala de espera y lo ven todos.
//
//   - El traje cambia el material del cuerpo; el color lo tine encima con un
//     MaterialPropertyBlock (no crea materiales ni toca los compartidos).
//   - Los accesorios cuelgan de los huesos humanos del Animator, asi que valen
//     para cualquier modelo Humanoid.
//   - Lo que hay para elegir esta en CatalogoAspecto; lo elegido se guarda en el
//     equipo y en la cuenta (PreferenciasAspecto).
//
// Va en el prefab del jugador. Si se cambia el modelo, revisar "Cuerpo" aqui y
// el catalogo (ver CatalogoAspecto).
public class AspectoJugador : NetworkBehaviour
{
    [Header("Modelo")]
    [Tooltip("Renderers del cuerpo de tercera persona (todas las LOD). Vacio = los SkinnedMeshRenderer " +
             "que no cuelgan de la camara (las manos de primera persona si cuelgan de ella).")]
    [SerializeField] private Renderer[] cuerpo = new Renderer[0];
    [Tooltip("Hueco del material que cambia con el traje (en un modelo de un solo material, 0)")]
    [SerializeField] private int ranuraMaterial = 0;

    private readonly NetworkVariable<ulong> netAspecto = new NetworkVariable<ulong>(
        DatosAspecto.PorDefecto.Empaquetar(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>Lo que lleva puesto ahora, ya comprobado contra el catalogo.</summary>
    public DatosAspecto Actual => DatosAspecto.Desempaquetar(netAspecto.Value).Validado(CatalogoAspecto.Instancia);

    /// <summary>Ha cambiado de aspecto (la sala lo usa para el destello bajo sus pies).</summary>
    public event System.Action AlCambiar;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorClasico = Shader.PropertyToID("_Color");   // por si un modelo futuro no es URP Lit

    private MaterialPropertyBlock _bloque;
    private Renderer[] _cuerpo;
    private Material[] _originales;
    private readonly GameObject[] _puestos = new GameObject[CatalogoAspecto.Ranuras];
    private readonly int[] _indicePuesto = { DatosAspecto.Ninguno, DatosAspecto.Ninguno, DatosAspecto.Ninguno };

    public override void OnNetworkSpawn()
    {
        netAspecto.OnValueChanged += AlCambiarRed;

        if (IsOwner)
        {
            netAspecto.Value = PreferenciasAspecto.Actual.Empaquetar();
            PreferenciasAspecto.AlCambiar += AlCambiarPreferencias;
            PreferenciasAspecto.TraerDeCuenta();
        }
        Aplicar();
    }

    public override void OnNetworkDespawn()
    {
        netAspecto.OnValueChanged -= AlCambiarRed;
        PreferenciasAspecto.AlCambiar -= AlCambiarPreferencias;
    }

    private void AlCambiarRed(ulong antes, ulong ahora)
    {
        if (antes == ahora) return;
        Aplicar();
        AlCambiar?.Invoke();
    }

    // Ha llegado de la cuenta lo elegido en otro dispositivo
    private void AlCambiarPreferencias()
    {
        if (IsOwner && IsSpawned) netAspecto.Value = PreferenciasAspecto.Actual.Empaquetar();
    }

    /// <summary>El jugador local elige otro aspecto en la taquilla.</summary>
    public void Elegir(DatosAspecto d)
    {
        if (!IsOwner || !IsSpawned) return;
        d = d.Validado(CatalogoAspecto.Instancia);
        PreferenciasAspecto.Guardar(d);
        netAspecto.Value = d.Empaquetar();
    }

    // ---------- Vestir ----------

    private void Aplicar()
    {
        var catalogo = CatalogoAspecto.Instancia;
        if (catalogo == null) return;
        var d = Actual;
        Renderer[] rs = Cuerpo();

        // Traje: el material del cuerpo (o el original si el traje no trae uno)
        var traje = catalogo.TrajeEn(d.traje);
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null) continue;
            var mats = r.sharedMaterials;
            if (ranuraMaterial >= mats.Length) continue;
            Material m = traje != null && traje.material != null ? traje.material : _originales[i];
            if (m != null && mats[ranuraMaterial] != m)
            {
                mats[ranuraMaterial] = m;
                r.sharedMaterials = mats;
            }
        }

        // Color: tinte encima del traje
        var tono = catalogo.ColorEn(d.color);
        Color color = tono != null ? tono.color : Color.white;
        if (_bloque == null) _bloque = new MaterialPropertyBlock();
        foreach (var r in rs)
        {
            if (r == null) continue;
            r.GetPropertyBlock(_bloque);
            _bloque.SetColor(BaseColor, color);
            _bloque.SetColor(ColorClasico, color);
            r.SetPropertyBlock(_bloque);
        }

        // Accesorios: uno por ranura
        for (int ranura = 0; ranura < CatalogoAspecto.Ranuras; ranura++)
        {
            int indice = d.Accesorio((CatalogoAspecto.Ranura)ranura);
            if (indice == _indicePuesto[ranura]) continue;
            if (_puestos[ranura] != null) Destroy(_puestos[ranura]);
            _puestos[ranura] = Poner(catalogo.AccesorioEn(indice));
            _indicePuesto[ranura] = indice;
        }
    }

    private Renderer[] Cuerpo()
    {
        if (_cuerpo != null) return _cuerpo;

        bool configurado = cuerpo != null && cuerpo.Length > 0;
        if (configurado)
            foreach (var r in cuerpo) if (r == null) { configurado = false; break; }

        if (configurado) _cuerpo = cuerpo;
        else
        {
            // Sin configurar: lo que no cuelga de la camara (alli van las manos de primera persona)
            var lista = new System.Collections.Generic.List<Renderer>();
            Camera camara = GetComponentInChildren<Camera>(true);
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (camara == null || !r.transform.IsChildOf(camara.transform)) lista.Add(r);
            _cuerpo = lista.ToArray();
        }

        _originales = new Material[_cuerpo.Length];
        for (int i = 0; i < _cuerpo.Length; i++)
        {
            var mats = _cuerpo[i] != null ? _cuerpo[i].sharedMaterials : null;
            _originales[i] = mats != null && ranuraMaterial < mats.Length ? mats[ranuraMaterial] : null;
        }
        return _cuerpo;
    }

    private GameObject Poner(CatalogoAspecto.Accesorio a)
    {
        if (a == null || a.prefab == null) return null;
        var animator = GetComponent<Animator>();
        Transform hueso = animator != null && animator.isHuman ? animator.GetBoneTransform(a.hueso) : null;
        if (hueso == null) return null;

        var go = Instantiate(a.prefab, hueso);
        go.name = "Accesorio_" + a.id;
        go.transform.localPosition = a.posicion;
        go.transform.localRotation = Quaternion.Euler(a.rotacion);
        go.transform.localScale = a.escala;

        // Solo se ve: no choca con nada (ni con el ragdoll al morir)
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        IgualarCapa(go);
        return go;
    }

    // En la misma capa que el cuerpo: asi el dueno no ve lo suyo en primera persona
    // y las camaras de la sala y de espectador si (ver PlayerVisual)
    private void IgualarCapa(GameObject go)
    {
        Renderer[] rs = Cuerpo();
        if (go == null || rs.Length == 0 || rs[0] == null) return;
        int capa = rs[0].gameObject.layer;
        go.layer = capa;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = capa;
    }

    // PlayerVisual puede cambiar la capa del cuerpo despues (al ganar o perder la propiedad)
    void LateUpdate()
    {
        Renderer[] rs = _cuerpo;
        if (rs == null || rs.Length == 0 || rs[0] == null) return;
        int capa = rs[0].gameObject.layer;
        for (int i = 0; i < _puestos.Length; i++)
            if (_puestos[i] != null && _puestos[i].layer != capa) IgualarCapa(_puestos[i]);
    }
}
