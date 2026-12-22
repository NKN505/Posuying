using UnityEngine;

// El arma en la mano del cuerpo entero de un jugador: es la que ven los demas.
//
// Las armas de verdad cuelgan de la camara y solo existen para su dueno. Aqui se
// copia su malla a la mano derecha del cuerpo. No viaja nada nuevo por la red: se
// sabe cual lleva por el hueco elegido del cinturon, igual que hace CambioArma.
// La capa se iguala a la del cuerpo, asi que uno no ve la suya pero su camara de
// espectador si. La pone NetworkPlayer en cada copia.
[DefaultExecutionOrder(150)]        // despues de PlayerProceduralAim, que mueve el torso
public class ArmasVista : MonoBehaviour
{
    private ArmaDeFuego[] _armas;
    private GameObject[] _copias;
    private Transform[] _bocas;
    private Renderer _cuerpo;
    private Inventory _inventario;
    private Light _luz;
    private float _luzHasta;
    private int _visible = -1;
    private bool _machete;          // sin arma elegida, lleva el machete
    private PlayerProceduralAim _mirada;

    private void Start()
    {
        var animador = GetComponent<Animator>();
        _inventario = GetComponent<Inventory>();
        _mirada = GetComponent<PlayerProceduralAim>();
        _armas = GetComponentsInChildren<ArmaDeFuego>(true);
        Transform mano = animador != null && animador.isHuman ? animador.GetBoneTransform(HumanBodyBones.RightHand) : null;
        foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (_cuerpo == null && s.GetComponentInParent<Camera>(true) == null) _cuerpo = s;
        if (mano == null || _cuerpo == null || _inventario == null || _armas.Length == 0) { enabled = false; return; }

        _copias = new GameObject[_armas.Length];
        _bocas = new Transform[_armas.Length];
        for (int i = 0; i < _armas.Length; i++) Copiar(i, mano);
    }

    // Los dos esqueletos son de la misma familia: la mano y su punto de agarre tienen
    // los mismos ejes, y el arma va igual respecto a uno que respecto al otro.
    private void Copiar(int i, Transform mano)
    {
        Transform arma = _armas[i].transform, manoFP = arma.parent;
        Transform agarreFP = PuntoDeAgarre(manoFP), agarre = PuntoDeAgarre(mano);
        float escala = manoFP.lossyScale.x;

        var copia = new GameObject("Vista de " + arma.name);
        copia.transform.SetParent(mano, false);
        Vector3 desdeAgarre = arma.localPosition - (agarreFP != null ? agarreFP.localPosition : Vector3.zero);
        copia.transform.localPosition = (agarre != null ? agarre.localPosition : Vector3.zero) + desdeAgarre * escala;
        copia.transform.localRotation = arma.localRotation;

        foreach (var malla in arma.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filtro = malla.GetComponent<MeshFilter>();
            if (filtro == null || filtro.sharedMesh == null || !malla.enabled || !Encendida(malla.transform, arma)) continue;
            var trozo = new GameObject(malla.name);
            trozo.transform.SetParent(copia.transform, false);
            trozo.transform.localPosition = arma.InverseTransformPoint(malla.transform.position);
            trozo.transform.localRotation = Quaternion.Inverse(arma.rotation) * malla.transform.rotation;
            trozo.transform.localScale = malla.transform.lossyScale;
            trozo.AddComponent<MeshFilter>().sharedMesh = filtro.sharedMesh;
            trozo.AddComponent<MeshRenderer>().sharedMaterials = malla.sharedMaterials;
        }

        Transform boca = _armas[i].GetMuzzle();
        if (boca != null)
        {
            _bocas[i] = new GameObject("Boca").transform;
            _bocas[i].SetParent(copia.transform, false);
            _bocas[i].localPosition = arma.InverseTransformPoint(boca.position);
        }
        copia.SetActive(false);
        _copias[i] = copia;
    }

    private static Transform PuntoDeAgarre(Transform mano)
    {
        foreach (Transform t in mano)
            if (t.name.EndsWith("RightHandWeapon") || t.name.EndsWith("AttachHandRight")) return t;
        return null;
    }

    private static bool Encendida(Transform t, Transform hasta)
    {
        for (; t != null && t != hasta; t = t.parent) if (!t.gameObject.activeSelf) return false;
        return true;
    }

    private void LateUpdate()
    {
        int quiero = UIState.SalaAbierta ? -1 : Elegida();      // en la sala posan con las manos libres
        bool machete = quiero < 0 && !UIState.SalaAbierta && _inventario.SlotCount > 0;
        if (machete != _machete)
        {
            _machete = machete;
            ManoMachete.EmpunarEnElCuerpo(transform, machete);
        }
        if (quiero != _visible)
        {
            _visible = quiero;
            for (int i = 0; i < _copias.Length; i++) _copias[i].SetActive(i == quiero);
        }
        if (_visible >= 0)
        {
            int capa = _cuerpo.gameObject.layer;
            if (_copias[_visible].layer != capa)
                foreach (var t in _copias[_visible].GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capa;
            Apuntar();
        }
        if (_luz != null && _luz.enabled && Time.time > _luzHasta) _luz.enabled = false;
    }

    // La muneca de la animacion deja el canon mirando algo hacia arriba. Se corrige
    // para que apunte a donde mira el jugador; si la pose lo lleva a otro lado
    // (corriendo, cayendo) se deja como este.
    private void Apuntar()
    {
        Transform arma = _copias[_visible].transform;
        arma.localRotation = _armas[_visible].transform.localRotation;
        Vector3 mira = transform.rotation * Quaternion.Euler(_mirada != null ? _mirada.Pitch : 0f, 0f, 0f) * Vector3.forward;
        float cuanto = 1f - Mathf.InverseLerp(35f, 60f, Vector3.Angle(arma.forward, mira));
        arma.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(arma.forward, mira), cuanto) * arma.rotation;
    }

    private int Elegida()
    {
        ItemData elegido = _inventario.GetItemAt(_inventario.SelectedIndex);
        if (elegido == null) return -1;
        for (int i = 0; i < _armas.Length; i++)
            if (_armas[i].ObjetoInventario == elegido) return i;
        return -1;
    }

    /// <summary>Un destello en la boca del arma. Solo en las copias de los demas.</summary>
    public void Fogonazo()
    {
        if (_copias == null || _visible < 0 || _bocas[_visible] == null) return;
        if (_luz == null)
        {
            _luz = new GameObject("Fogonazo").AddComponent<Light>();
            _luz.type = LightType.Point;
            _luz.color = new Color(1f, 0.75f, 0.4f);
            _luz.range = 6f;
            _luz.intensity = 8f;
        }
        _luz.transform.SetParent(_bocas[_visible], false);
        _luz.transform.localPosition = Vector3.zero;
        _luz.enabled = true;
        _luzHasta = Time.time + 0.05f;
    }
}
