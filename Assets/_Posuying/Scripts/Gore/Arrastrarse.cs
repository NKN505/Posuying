using System.Collections.Generic;
using UnityEngine;

// Enemigo sin alguna pierna: cae al suelo y sigue avanzando a rastras.
//
// No hay animacion de arrastrarse, y harian falta varias (cada enemigo tiene un
// esqueleto distinto). Se hace por codigo encima de la animacion que toque:
// despues de que el Animator ponga la pose, se tumba el tronco, se levanta la
// cabeza y los brazos que queden van tirando por turnos segun lo que avanza.
//
// Es solo visual y de cada maquina. Quien frena al enemigo es el servidor
// (EnemyBehaviour.FactorVelocidad). Lo anade Desmembrable; no va en prefabs.
//
// Antes que RagdollDeath: asi mide y suelta el cadaver ya tumbado.
[DefaultExecutionOrder(-50)]
public class Arrastrarse : MonoBehaviour
{
    private class Extremidad
    {
        public Transform hombro, codo, punta;     // en una pierna: cadera, rodilla, pie
        public float lado;      // -1 izquierda, 1 derecha
        public float turno;     // desfase: uno tira mientras el otro vuelve
    }

    private Transform _pelvis, _cabeza;
    // El hueso que se mueve de verdad: la raiz del ragdoll. En algunos esqueletos
    // esta por encima de la pelvis; moviendo solo la pelvis, al morir las
    // articulaciones tiraban cada una por su lado y el tronco se estiraba.
    private Transform _base;
    private readonly List<Transform> _hombros = new List<Transform>();
    private readonly List<Extremidad> _brazos = new List<Extremidad>();
    private readonly List<Extremidad> _piernas = new List<Extremidad>();
    private readonly List<Transform> _tocados = new List<Transform>();
    private Vector3 _posBase;
    private Quaternion[] _giros;
    private bool _guardado;

    private RagdollDeath _ragdoll;
    private EnemyLocomotionAnimator _locomocion;
    private float _alturaRaiz;      // de la raiz al suelo
    private float _escala = 1f;     // respecto a una persona
    private float _peso, _pesoBrazos = 1f, _fase;
    private Vector3 _anterior;

    /// <summary>
    /// Devuelve null si el esqueleto no es de dos piernas (el Alertador, el Nemesis):
    /// esos solo pierden velocidad.
    /// </summary>
    public static Arrastrarse Empezar(Desmembrable cuerpo)
    {
        var ya = cuerpo.GetComponent<Arrastrarse>();
        if (ya != null) return ya;

        var piernas = cuerpo.Miembros(TipoMiembro.Pierna);
        var brazos = cuerpo.Miembros(TipoMiembro.Brazo);
        if (piernas.Count != 2 || brazos.Count == 0) return null;

        // La pelvis: el hueso del que cuelgan las dos piernas y los brazos
        Transform pelvis = piernas[0].raiz.parent;
        while (pelvis != null && pelvis != cuerpo.transform)
        {
            bool todos = piernas[1].raiz.IsChildOf(pelvis);
            foreach (var b in brazos) todos &= b.raiz.IsChildOf(pelvis);
            if (todos) break;
            pelvis = pelvis.parent;
        }
        if (pelvis == null || pelvis == cuerpo.transform) return null;

        var a = cuerpo.gameObject.AddComponent<Arrastrarse>();
        a.Montar(cuerpo, pelvis, piernas, brazos);
        return a;
    }

    private void Montar(Desmembrable cuerpo, Transform pelvis, List<Desmembrable.Miembro> piernas, List<Desmembrable.Miembro> brazos)
    {
        _pelvis = _base = pelvis;
        for (Transform t = pelvis; t != null && t != transform; t = t.parent)
            if (t.GetComponent<Rigidbody>() != null) _base = t;
        _ragdoll = GetComponent<RagdollDeath>();
        _locomocion = GetComponent<EnemyLocomotionAnimator>();
        _anterior = transform.position;

        var agente = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agente != null) _alturaRaiz = agente.baseOffset * Mathf.Abs(transform.lossyScale.y);
        _escala = Mathf.Clamp((piernas[0].raiz.position.y - Suelo().y) / 0.95f, 0.5f, 2.5f);

        var cabezas = cuerpo.Miembros(TipoMiembro.Cabeza);
        if (cabezas.Count > 0) _cabeza = cabezas[0].raiz;

        _tocados.Add(_base);
        if (_cabeza != null) _tocados.Add(_cabeza);
        foreach (var m in brazos)
        {
            _hombros.Add(m.raiz);
            float lado = Vector3.Dot(m.raiz.position - pelvis.position, transform.right) >= 0f ? 1f : -1f;
            _brazos.Add(new Extremidad { hombro = m.raiz, codo = m.medio, punta = m.punta, lado = lado, turno = lado > 0f ? 0f : Mathf.PI });
            _tocados.Add(m.raiz);
            if (m.medio != null) _tocados.Add(m.medio);
        }
        foreach (var m in piernas)
        {
            float lado = Vector3.Dot(m.raiz.position - pelvis.position, transform.right) >= 0f ? 1f : -1f;
            _piernas.Add(new Extremidad { hombro = m.raiz, codo = m.medio, punta = m.punta, lado = lado });
            _tocados.Add(m.raiz);
            if (m.medio != null) _tocados.Add(m.medio);
        }
        _giros = new Quaternion[_tocados.Count];

        BajarCapsula();
        BajarBarra();
    }

    private Vector3 Suelo() { return transform.position - Vector3.up * _alturaRaiz; }

    // La capsula que reciben las balas y los golpes, a ras de suelo
    private void BajarCapsula()
    {
        // Las zonas del cuerpo toman sus medidas de la capsula de pie
        var enemigo = GetComponent<EnemyBehaviour>();
        if (enemigo != null) ZonasCuerpo.Asegurar(enemigo);

        var cc = GetComponent<CharacterController>();
        if (cc == null) return;
        float pies = cc.center.y - cc.height * 0.5f;
        float alto = Mathf.Min(cc.height, Mathf.Max(cc.radius * 2f, cc.height * 0.45f));
        cc.height = alto;
        cc.center = new Vector3(cc.center.x, pies + alto * 0.5f, cc.center.z);
    }

    private void BajarBarra()
    {
        var barra = GetComponentInChildren<EnemyHealthBar>(true);
        if (barra == null || barra.transform == transform) return;
        Vector3 p = barra.transform.position;
        p.y = Mathf.Min(p.y, Suelo().y + 1.15f * _escala);
        barra.transform.position = p;
    }

    // Si el Animator no reescribe algun hueso, los giros se irian sumando: se
    // devuelve cada uno a como estaba antes de que el Animator pase
    private void Update()
    {
        if (!_guardado) return;
        _guardado = false;
        if (_ragdoll != null && _ragdoll.EnRagdoll) return;
        _base.localPosition = _posBase;
        for (int i = 0; i < _tocados.Count; i++) _tocados[i].localRotation = _giros[i];
    }

    private void LateUpdate()
    {
        if (_ragdoll != null && _ragdoll.EnRagdoll) { enabled = false; return; }

        _posBase = _base.localPosition;
        for (int i = 0; i < _tocados.Count; i++) _giros[i] = _tocados[i].localRotation;
        _guardado = true;

        _peso = Mathf.MoveTowards(_peso, 1f, Time.deltaTime / 0.45f);
        float w = _peso * _peso * (3f - 2f * _peso);

        Vector3 paso = transform.position - _anterior;
        _anterior = transform.position;
        paso.y = 0f;
        _fase += Mathf.Min(paso.magnitude, 0.5f) / (0.5f * _escala) * Mathf.PI;

        // Tronco: boca abajo, con el pecho algo levantado
        Vector3 pecho = Vector3.zero;
        foreach (var h in _hombros) pecho += h.position;
        pecho /= _hombros.Count;
        Vector3 delante = transform.forward;
        float vaiven = Mathf.Sin(_fase);
        Vector3 quiero = delante + Vector3.up * 0.28f + transform.right * vaiven * 0.08f;
        Vector3 pelvis = _pelvis.position;
        Vector3 destino = Vector3.Lerp(pelvis, Suelo() + Vector3.up * 0.17f * _escala - delante * 0.45f * _escala, w);
        Quaternion tumba = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(pecho - pelvis, quiero), w);
        _base.SetPositionAndRotation(destino + tumba * (_base.position - pelvis), tumba * _base.rotation);

        // Cabeza: mirando al frente
        if (_cabeza != null)
            _cabeza.rotation = Quaternion.AngleAxis(-55f * w, transform.right) * _cabeza.rotation;

        // Piernas (o lo que quede): estiradas hacia atras, a ras de suelo
        foreach (var p in _piernas)
        {
            if (p.codo == null) continue;
            float empuja = Mathf.Sin(_fase + (p.lado > 0f ? 0f : Mathf.PI));
            Vector3 fuera = transform.right * p.lado;
            Orientar(p.hombro, p.codo.position, -delante + fuera * (0.25f + 0.15f * empuja) - Vector3.up * 0.08f, w);
            if (p.punta != null)
                Orientar(p.codo, p.punta.position, -delante - fuera * 0.1f * empuja - Vector3.up * 0.02f, w);
        }

        // Brazos: por turnos, estirar y tirar. En el zarpazo manda su animacion.
        bool golpeando = _locomocion != null && _locomocion.EnOneShot;
        _pesoBrazos = Mathf.MoveTowards(_pesoBrazos, golpeando ? 0.35f : 1f, Time.deltaTime * 6f);
        float wb = w * _pesoBrazos;
        foreach (var b in _brazos)
        {
            float s = Mathf.Sin(_fase + b.turno);
            float alza = Mathf.Max(0f, Mathf.Cos(_fase + b.turno)) * 0.25f;     // levanta la mano al adelantarla
            Vector3 fuera = transform.right * b.lado;
            Vector3 finBrazo = b.codo != null ? b.codo.position : (b.punta != null ? b.punta.position : b.hombro.position);
            Orientar(b.hombro, finBrazo, delante * (0.55f + 0.5f * s) + fuera * 0.6f + Vector3.up * (alza - 0.12f), wb);
            if (b.codo != null && b.punta != null)
                Orientar(b.codo, b.punta.position, delante - fuera * 0.2f + Vector3.up * (alza - 0.3f), wb);
        }
    }

    private static void Orientar(Transform hueso, Vector3 hasta, Vector3 direccion, float w)
    {
        Vector3 ahora = hasta - hueso.position;
        if (ahora.sqrMagnitude < 1e-6f) return;
        hueso.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(ahora, direccion), w) * hueso.rotation;
    }
}
