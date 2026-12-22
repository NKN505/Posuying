using UnityEngine;

// El machete en primera persona. Dos formas de llevarlo, una por componente:
//   - Golpe rapido con un arma en la mano: lo saca la izquierda, corta y lo guarda.
//   - Empunado (sin arma elegida, ver CambioArma): fijo en la derecha, y los mismos
//     golpes salen de ahi y vuelven ahi.
// Las trayectorias estan escritas para la izquierda; la derecha es su reflejo en X.
//
// En el golpe rapido:
// La mano suelta el arma, baja a por el machete, cruza la vista en la direccion del
// tajo y vuelve. La derecha se queda con el arma y solo la aparta un poco.
//
// No hay animacion hecha: cada fotograma se recoloca el brazo izquierdo ENCIMA de lo
// que haya dejado el Animator (hombro, codo, muneca y dedos). Por eso va detras de
// Weapon en LateUpdate, y en Update deshace lo suyo.
// Solo es la imagen: el dano es de PlayerCombat.
//
// El mismo movimiento vale para el cuerpo entero (EnElCuerpo), que es lo que ven los
// demas: alli la "camara" es un punto a la altura de los ojos.
[DefaultExecutionOrder(200)]
public class ManoMachete : MonoBehaviour
{
    // Momentos del golpe, en segundos
    private const float Cadera = 0.08f, Arranque = 0.17f, Final = 0.29f, Guardado = 0.42f, Fin = 0.62f;
    /// <summary>Cuando pasa la hoja por el centro: ahi es donde tiene que hacer dano.</summary>
    public const float MomentoDelCorte = 0.22f;

    // Y los del empujon, que es mas corto: atras, golpe hacia delante y fuera
    private const float Listo = 0.13f, Estirado = 0.2f, Aguanta = 0.26f;
    public const float MomentoDelEmpujon = 0.18f;

    // Todo en metros y en el espacio de la camara
    private static readonly Vector3 Hombro = new Vector3(-0.2f, -0.3f, -0.06f);
    private static readonly Vector3 PunoCadera = new Vector3(-0.3f, -0.5f, 0.15f);
    private static readonly Vector3 PunoCentro = new Vector3(-0.03f, -0.13f, 0.36f);
    private static readonly Vector3 HaciaElCodo = new Vector3(-0.7f, -1f, -0.1f);
    private const float Recorrido = 0.2f;           // del puno, a cada lado del centro
    private const float ArcoAntes = 75f, ArcoDespues = 60f;
    private const float InclinacionAgarre = 32f;    // el mango cruza la palma en diagonal
    private const float MunecaMaxima = 55f;         // grados que se dobla respecto al antebrazo

    private Transform _cam, _soporte, _brazo, _antebrazo, _giro, _mano, _manoDerecha, _machete;
    private Transform[] _huesos;                    // todos los que se tocan
    private Vector3[] _posiciones;
    private Quaternion[] _rotaciones;
    private bool _tocados;

    private Transform[] _dedos;
    private Quaternion[] _puno;                     // giro local de cada dedo con el puno cerrado
    private Vector3 _dedosMano, _pulgarMano, _palmaMano;    // ejes de la mano, en su espacio
    private Quaternion _macheteEnMano;

    // Empunado: donde descansa el puno y como queda la hoja (reflejado, como todo)
    private static readonly Vector3 PunoReposo = new Vector3(-0.25f, -0.25f, 0.4f);
    private static readonly Vector3 HojaReposo = new Vector3(0.12f, 0.6f, 0.8f);
    private const float TiempoSacar = 0.3f;

    private bool _derecha, _fijo;
    private float _sacado;                          // 0 = fuera de la vista, 1 = en su sitio
    private Transform _otroBrazo, _otroAntebrazo;   // el izquierdo, que cuelga mientras tanto
    private PlayerDownedState _estado;

    private Vector3 _tajo = Vector3.right;
    private float _t = Fin;
    private Quaternion _hoja;
    private bool _hayHoja;
    private Vector3 _soporteMovido;
    private Quaternion _soporteGirado = Quaternion.identity;

    /// <summary>'tajo' en el espacio de la camara: (1,0,0) es de izquierda a derecha.</summary>
    public static void Tajo(Camera camara, Vector3 tajo)
    {
        if (camara != null) LaQueGolpea(camara.gameObject).Empezar(tajo, false);
    }

    private static ManoMachete De(GameObject donde, bool derecha)
    {
        foreach (var m in donde.GetComponents<ManoMachete>()) if (m._derecha == derecha) return m;
        var mano = donde.AddComponent<ManoMachete>();
        mano._derecha = derecha;
        return mano;
    }

    // La derecha si lleva el machete empunado; si no, la izquierda
    private static ManoMachete LaQueGolpea(GameObject donde)
    {
        foreach (var m in donde.GetComponents<ManoMachete>()) if (m._derecha && m._fijo) return m;
        return De(donde, false);
    }

    /// <summary>Llevar (o guardar) el machete en la mano derecha, en primera persona.</summary>
    public static void Empunar(Camera camara, bool si)
    {
        if (camara != null) De(camara.gameObject, true).Fijar(si);
    }

    /// <summary>Lo mismo en el cuerpo de tercera persona.</summary>
    public static void EmpunarEnElCuerpo(Transform jugador, bool si)
    {
        var mano = De(jugador.gameObject, true);
        mano._enCuerpo = true;
        mano.Fijar(si);
    }

    private void Fijar(bool si)
    {
        if (si && _mano == null && !Preparar()) return;
        _fijo = si;
        _sacado = 0f;
        _t = Fin;
        _hayHoja = false;
        enabled = si;
    }

    /// <summary>El mismo golpe en el cuerpo de tercera persona de 'jugador'.</summary>
    public static void EnElCuerpo(Transform jugador, Vector3 tajo, bool empujon)
    {
        var mano = LaQueGolpea(jugador.gameObject);
        mano._enCuerpo = true;
        mano.Empezar(tajo, empujon);
    }

    /// <summary>Ha dado en carne: la hoja se frena un instante y, si corta, se mancha.</summary>
    public static void Clavar(Camera camara, bool corta)
    {
        var mano = camara != null ? LaQueGolpea(camara.gameObject) : null;
        if (mano == null || mano._machete == null) return;
        mano._frenadaHasta = Time.time + (corta ? 0.07f : 0.04f);
        if (corta) SangreEnHoja.Manchar(mano._machete);
    }

    private bool _enCuerpo;
    private float _frenadaHasta;
    private Animator _animador;
    private PlayerProceduralAim _mirada;
    private Transform _cabeza;

    /// <summary>El machete de plano por delante, para quitarse a alguien de encima.</summary>
    public static void Empujon(Camera camara)
    {
        if (camara != null) LaQueGolpea(camara.gameObject).Empezar(Vector3.right, true);
    }

    private bool _empujon;

    private void Empezar(Vector3 tajo, bool empujon)
    {
        if (_mano == null && !Preparar()) return;
        _empujon = empujon;

        // De abajo arriba en vertical la muneca no da: se hace en diagonal
        tajo.z = 0f;
        if (tajo.y > 0.7f) tajo = new Vector3(tajo.x < 0f ? -1f : 1f, 1f, 0f);
        _tajo = Reflejo(tajo.normalized);
        _sacado = 1f;
        _t = 0f;
        _hayHoja = false;
        enabled = true;
    }

    // ---------- Preparacion ----------

    // De la mano izquierda a la derecha, y al reves
    private Vector3 Reflejo(Vector3 v) { return _derecha ? new Vector3(-v.x, v.y, v.z) : v; }
    private string Lado { get { return _derecha ? "Right" : "Left"; } }

    private bool Preparar()
    {
        string mia = Lado + "Hand";
        var prefab = AjustesGore.Cargar().machete;
        if (prefab == null) return false;

        Transform raiz = transform;
        if (_enCuerpo)
        {
            _animador = GetComponent<Animator>();
            _mirada = GetComponent<PlayerProceduralAim>();
            if (_animador == null || !_animador.isHuman) return false;
            _cabeza = _animador.GetBoneTransform(HumanBodyBones.Head);
            _estado = GetComponent<PlayerDownedState>();
            _cam = new GameObject("Vista del golpe").transform;
            _cam.SetParent(transform, false);
        }
        else
        {
            _cam = transform;
            raiz = _cam.Find("Weapon Holder");
            if (raiz == null) return false;
            if (!_derecha) _soporte = raiz;         // con la derecha no hay arma que apartar
        }

        SkinnedMeshRenderer malla = null;
        foreach (var s in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (malla == null && Hueso(s, "LeftHand") >= 0 && (!_enCuerpo || s.GetComponentInParent<Camera>(true) == null)) malla = s;
        if (malla == null) return false;

        var h = malla.bones;
        _brazo = h[Hueso(malla, Lado + "Arm")];
        _antebrazo = h[Hueso(malla, Lado + "ForeArm")];
        if (_derecha)
        {
            _otroBrazo = h[Hueso(malla, "LeftArm")];
            _otroAntebrazo = h[Hueso(malla, "LeftForeArm")];
        }
        int iGiro = Hueso(malla, Lado + "ForeArmRoll");       // no todos los esqueletos lo tienen
        _giro = iGiro >= 0 ? h[iGiro] : null;
        _manoDerecha = h[Hueso(malla, "RightHand")];
        int iMano = Hueso(malla, mia);
        _mano = h[iMano];

        // Ejes de la mano, sacados de la pose original del modelo (mano abierta)
        var enlaces = malla.sharedMesh.bindposes;
        System.Func<string, Vector3> sitio = n => enlaces[iMano].MultiplyPoint3x4(enlaces[Hueso(malla, n)].inverse.GetColumn(3));
        _dedosMano = sitio(mia + "Middle1").normalized;
        _pulgarMano = Vector3.ProjectOnPlane(sitio(mia + "Index1") - sitio(Hueso(malla, mia + "Pinky1") >= 0 ? mia + "Pinky1" : mia + "Middle1"), _dedosMano).normalized;
        _palmaMano = Vector3.Cross(_pulgarMano, _dedosMano) * (_derecha ? -1f : 1f);

        Transform nudillo = h[Hueso(malla, mia + "Middle1")];
        _largoMano = Vector3.Distance(nudillo.position, _mano.position);

        CerrarPuno(malla, enlaces, iMano);

        // La hoja (+Y) sale por el lado del pulgar y el filo (+X) por el de los nudillos
        float a = InclinacionAgarre * Mathf.Deg2Rad;
        Vector3 hoja = _pulgarMano * Mathf.Cos(a) + _dedosMano * Mathf.Sin(a);
        Vector3 filo = _dedosMano * Mathf.Cos(a) - _pulgarMano * Mathf.Sin(a);
        _macheteEnMano = Orientar(hoja, filo);

        _machete = Instantiate(prefab, _mano).transform;
        _machete.localScale = Vector3.one / Mathf.Max(1e-4f, _mano.lossyScale.x);
        foreach (var r in _machete.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = malla.gameObject.layer;
        _machete.localRotation = _macheteEnMano;
        _machete.localPosition = PunoEnMano / Mathf.Max(1e-4f, _mano.lossyScale.x);
        _machete.gameObject.SetActive(false);

        var tocados = new System.Collections.Generic.List<Transform> { _brazo, _antebrazo, _mano };
        if (_giro != null) tocados.Add(_giro);
        if (_otroBrazo != null) { tocados.Add(_otroBrazo); tocados.Add(_otroAntebrazo); }
        tocados.AddRange(_dedos);
        _huesos = tocados.ToArray();
        _posiciones = new Vector3[_huesos.Length];
        _rotaciones = new Quaternion[_huesos.Length];
        return true;
    }

    // Centro del puno cerrado, en metros y en los ejes de la mano
    private Vector3 PunoEnMano { get { return (_dedosMano * 0.93f + _palmaMano * 0.27f) * _largoMano; } }
    private float _largoMano;       // de la muneca a los nudillos

    private static int Hueso(SkinnedMeshRenderer malla, string nombre)
    {
        var h = malla.bones;
        for (int i = 0; i < h.Length; i++)
            if (h[i] != null && h[i].name.EndsWith("_" + nombre)) return i;
        return -1;
    }

    private static Quaternion Orientar(Vector3 hoja, Vector3 filo)
    {
        return Quaternion.LookRotation(Vector3.Cross(filo, hoja), hoja);
    }

    // Los dedos se enrollan hacia la palma desde la mano abierta del modelo
    private void CerrarPuno(SkinnedMeshRenderer malla, Matrix4x4[] enlaces, int iMano)
    {
        Vector3 eje = Vector3.Cross(_dedosMano, _palmaMano);
        string mia = Lado + "Hand", raizMenique = Lado + "InHandPinky";
        float[] cierre = { 45f, 110f, 170f };       // acumulado en cada falange
        var dedos = new System.Collections.Generic.List<Transform>();
        var giros = new System.Collections.Generic.List<Quaternion>();
        foreach (string dedo in new[] { "Index", "Middle", "Ring", "Pinky" })
        {
            Quaternion padre = Quaternion.identity;
            if (Hueso(malla, mia + dedo + "1") < 0) continue;       // manos de menos dedos
            if (dedo == "Pinky") padre = (enlaces[iMano] * enlaces[Hueso(malla, raizMenique)].inverse).rotation;
            for (int f = 0; f < 3; f++)
            {
                int i = Hueso(malla, mia + dedo + (f + 1));
                Quaternion q = Quaternion.AngleAxis(cierre[f] + (dedo == "Index" ? 30f : 0f), eje) * (enlaces[iMano] * enlaces[i].inverse).rotation;
                dedos.Add(malla.bones[i]);
                giros.Add(Quaternion.Inverse(padre) * q);
                padre = q;
            }
            if (dedo != "Pinky") continue;
            int raiz = Hueso(malla, raizMenique);
            dedos.Add(malla.bones[raiz]);
            giros.Add((enlaces[iMano] * enlaces[raiz].inverse).rotation);
        }
        _dedos = dedos.ToArray();
        _puno = giros.ToArray();
    }

    // ---------- Cada fotograma ----------

    private void Update() { Deshacer(); }

    private void OnDisable()
    {
        Deshacer();
        _t = Fin;
        if (_machete != null) _machete.gameObject.SetActive(false);
    }

    private void Deshacer()
    {
        if (!_tocados) return;
        _tocados = false;
        if (_soporte != null)
        {
            _soporte.localRotation = _soporte.localRotation * Quaternion.Inverse(_soporteGirado);
            _soporte.localPosition -= _soporteMovido;
        }
        for (int i = 0; i < _huesos.Length; i++)
        {
            _huesos[i].localPosition = _posiciones[i];
            _huesos[i].localRotation = _rotaciones[i];
        }
    }

    private void LateUpdate()
    {
        if (_mano == null) { enabled = false; return; }
        // Al clavarse casi se para un instante. Solo la imagen: el juego sigue
        _t += Time.deltaTime * (Time.time < _frenadaHasta ? 0.12f : 1f);
        if (!_fijo && (_t >= Fin || !_mano.gameObject.activeInHierarchy)) { enabled = false; return; }
        if (_enCuerpo)
        {
            // Ha caido: el cuerpo es del ragdoll, o de la animacion de abatido
            bool caido = !_animador.enabled || (_fijo && _estado != null && !_estado.CanAct);
            if (caido && !_fijo) { enabled = false; return; }
            if (caido) { if (_machete.gameObject.activeSelf) _machete.gameObject.SetActive(false); return; }
            _cam.position = _cabeza.position + transform.forward * 0.05f + Vector3.up * 0.08f;
            _cam.rotation = transform.rotation * Quaternion.Euler(_mirada != null ? _mirada.Pitch : 0f, 0f, 0f);
        }

        for (int i = 0; i < _huesos.Length; i++)
        {
            _posiciones[i] = _huesos[i].localPosition;
            _rotaciones[i] = _huesos[i].localRotation;
        }
        _tocados = true;

        // 0 = la mano sigue en el arma, 1 = es del machete
        float peso = _fijo ? 1f : Suave(0f, Cadera, _t) * (1f - Suave(Guardado, Fin, _t));
        if (_soporte != null) ApartarArma(Suave(0f, Arranque, _t) * (1f - Suave(Final, Fin, _t)));

        // Con la mano fuera de la vista se coge y se guarda el machete
        bool visible = _fijo || (_t > Cadera * 0.75f && _t < Guardado + 0.03f);
        if (_machete.gameObject.activeSelf != visible) _machete.gameObject.SetActive(visible);

        Vector3 puno;
        Quaternion hoja;
        Trayectoria(out puno, out hoja);
        if (_fijo)
        {
            // Al sacarlo sube desde abajo, y mientras se lleva respira un poco
            _sacado = Mathf.MoveTowards(_sacado, 1f, Time.deltaTime / TiempoSacar);
            puno += Vector3.down * (0.4f * (1f - Suave(0f, 1f, _sacado)) + 0.004f * Mathf.Sin(Time.time * 1.7f));
        }
        puno = Reflejo(puno);
        if (_derecha) hoja = Orientar(Reflejo(hoja * Vector3.up), Reflejo(hoja * Vector3.right));
        // Quita los quiebros entre un tramo y el siguiente
        _hoja = _hayHoja ? Quaternion.Slerp(_hoja, hoja, 1f - Mathf.Exp(-Time.deltaTime / 0.015f)) : hoja;
        _hayHoja = true;

        MoverBrazo(puno, _hoja * Quaternion.Inverse(_macheteEnMano), peso);

        if (_otroBrazo != null) ColgarElOtro();

        for (int i = 0; i < _dedos.Length; i++)
            _dedos[i].localRotation = Quaternion.Slerp(_dedos[i].localRotation, _puno[i], peso);
    }

    private void Trayectoria(out Vector3 puno, out Quaternion hoja)
    {
        Vector3 inicio = PunoCentro - _tajo * Recorrido + new Vector3(0f, 0.02f, -0.04f);
        Vector3 fin = PunoCentro + _tajo * Recorrido + new Vector3(0f, -0.03f, -0.05f);
        // De donde sale y a donde vuelve: la cadera, o la guardia si se lleva empunado
        Vector3 larga = (_fijo ? HojaReposo : new Vector3(-0.3f, -0.6f, 0.7f)).normalized;
        Quaternion funda = Orientar(larga, Vector3.ProjectOnPlane(Vector3.forward, larga).normalized);
        Vector3 PunoCadera = _fijo ? PunoReposo : ManoMachete.PunoCadera;

        if (_empujon) { TrayectoriaEmpujon(PunoCadera, funda, out puno, out hoja); return; }

        // En el tajo el puno no frena de golpe en los extremos: entra y sale con curva
        Vector3 impulso = _tajo * 1.2f;
        if (_t < Cadera) { puno = PunoCadera; hoja = funda; }
        else if (_t < Arranque)
        {
            puno = Curva(PunoCadera, Vector3.zero, inicio, impulso * 0.5f, Cadera, Arranque);
            hoja = Quaternion.Slerp(funda, Hoja(-ArcoAntes), Suave(Cadera, Arranque, _t));
        }
        else if (_t < Final)
        {
            puno = Curva(inicio, impulso * 0.5f, fin, impulso, Arranque, Final);
            hoja = Hoja(Mathf.Lerp(-ArcoAntes, ArcoDespues, Suave(Arranque, Final, _t)));
        }
        else if (_t < Guardado)
        {
            puno = Curva(fin, impulso, PunoCadera, Vector3.zero, Final, Guardado);
            hoja = Quaternion.Slerp(Hoja(ArcoDespues), funda, Suave(Final, Guardado, _t));
        }
        else { puno = PunoCadera; hoja = funda; }
    }

    private void TrayectoriaEmpujon(Vector3 PunoCadera, Quaternion funda, out Vector3 puno, out Quaternion hoja)
    {
        Vector3 recogido = new Vector3(-0.06f, -0.2f, 0.2f), delante = new Vector3(-0.02f, -0.1f, 0.46f);
        // Atravesada, apuntando a la derecha, y el filo hacia arriba
        Vector3 larga = new Vector3(1f, 0.3f, 0.15f).normalized;
        Quaternion plana = Orientar(larga, Vector3.ProjectOnPlane(new Vector3(0f, 0.8f, 0.6f), larga).normalized);

        if (_t < Cadera) { puno = PunoCadera; hoja = funda; }
        else if (_t < Listo)
        {
            puno = Curva(PunoCadera, Vector3.zero, recogido, Vector3.forward, Cadera, Listo);
            hoja = Quaternion.Slerp(funda, plana, Suave(Cadera, Listo, _t));
        }
        else if (_t < Estirado) { puno = Curva(recogido, Vector3.forward, delante, Vector3.zero, Listo, Estirado); hoja = plana; }
        else if (_t < Aguanta) { puno = delante; hoja = plana; }
        else
        {
            puno = Curva(delante, Vector3.zero, PunoCadera, Vector3.zero, Aguanta, Guardado);
            hoja = Quaternion.Slerp(plana, funda, Suave(Aguanta, Guardado, _t));
        }
    }

    // La hoja a 'grados' del frente, girando en el plano del tajo con el filo por delante
    private Quaternion Hoja(float grados)
    {
        Vector3 frente = Vector3.ProjectOnPlane(new Vector3(0f, 0.25f, 1f), _tajo).normalized;
        float a = grados * Mathf.Deg2Rad;
        return Orientar(frente * Mathf.Cos(a) + _tajo * Mathf.Sin(a), _tajo * Mathf.Cos(a) - frente * Mathf.Sin(a));
    }

    private Vector3 Curva(Vector3 a, Vector3 va, Vector3 b, Vector3 vb, float desde, float hasta)
    {
        float d = hasta - desde, s = Mathf.Clamp01((_t - desde) / d), s2 = s * s, s3 = s2 * s;
        return a * (2f * s3 - 3f * s2 + 1f) + va * (d * (s3 - 2f * s2 + s)) + b * (3f * s2 - 2f * s3) + vb * (d * (s3 - s2));
    }

    private static float Suave(float desde, float hasta, float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(desde, hasta, t));
    }

    // ---------- Brazo que lleva el machete ----------

    // Sin arma no hay nada que sujetar a dos manos: el izquierdo cae al costado. En
    // primera persona queda fuera de la vista.
    private void ColgarElOtro()
    {
        Quaternion q = _cam.rotation;
        if (_enCuerpo) q = transform.rotation;
        else _otroBrazo.position = _cam.TransformPoint(new Vector3(-0.3f, -0.55f, -0.15f));
        Vector3 codo = _otroAntebrazo.position - _otroBrazo.position;
        _otroBrazo.rotation = Quaternion.FromToRotation(codo, q * new Vector3(-0.22f, -1f, -0.05f)) * _otroBrazo.rotation;
        Vector3 mano = _otroAntebrazo.GetChild(0).position - _otroAntebrazo.position;
        _otroAntebrazo.rotation = Quaternion.FromToRotation(mano, q * new Vector3(-0.08f, -1f, 0.3f)) * _otroAntebrazo.rotation;
    }

    private void MoverBrazo(Vector3 puno, Quaternion giroMano, float peso)
    {
        Quaternion aCamara = Quaternion.Inverse(_cam.rotation);
        Vector3 hombro0 = _cam.InverseTransformPoint(_brazo.position);
        Vector3 codo0 = _cam.InverseTransformPoint(_antebrazo.position);
        Vector3 mano0 = _cam.InverseTransformPoint(_mano.position);
        Quaternion giroBrazo = aCamara * _brazo.rotation, giroAnte = aCamara * _antebrazo.rotation;
        Quaternion giroMano0 = aCamara * _mano.rotation;
        float largoBrazo = Vector3.Distance(hombro0, codo0), largoAnte = Vector3.Distance(codo0, mano0);

        // En primera persona el hombro no se ve y se pone donde conviene
        Vector3 hombro = _enCuerpo ? hombro0 : Vector3.Lerp(hombro0, Reflejo(Hombro), peso);
        Vector3 mano = Vector3.Lerp(mano0, puno - giroMano * PunoEnMano, peso);

        // Codo: triangulo de lados conocidos, doblado hacia abajo y hacia fuera
        Vector3 linea = mano - hombro;
        float largo = Mathf.Clamp(linea.magnitude, Mathf.Abs(largoBrazo - largoAnte) + 0.01f, (largoBrazo + largoAnte) * 0.995f);
        Vector3 dir = linea.normalized;
        mano = hombro + dir * largo;
        Vector3 polo = Vector3.Lerp((codo0 - hombro0).normalized, Reflejo(HaciaElCodo).normalized, peso);
        polo = Vector3.ProjectOnPlane(polo, dir).normalized;
        float x = (largoBrazo * largoBrazo - largoAnte * largoAnte + largo * largo) / (2f * largo);
        Vector3 codo = hombro + dir * x + polo * Mathf.Sqrt(Mathf.Max(0f, largoBrazo * largoBrazo - x * x));

        Vector3 eje = (mano - codo).normalized;
        giroBrazo = Quaternion.FromToRotation(codo0 - hombro0, codo - hombro) * giroBrazo;
        Quaternion gira = Quaternion.FromToRotation(mano0 - codo0, eje);
        giroAnte = gira * giroAnte;

        // La muneca no se dobla mas de lo que puede: si hace falta, cede la hoja
        Vector3 dedos = giroMano * _dedosMano;
        float doblada = Vector3.Angle(eje, dedos);
        if (doblada > MunecaMaxima)
            giroMano = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dedos, eje), 1f - MunecaMaxima / doblada) * giroMano;
        giroMano = Quaternion.Slerp(gira * giroMano0, giroMano, peso);

        // El giro sobre si misma se reparte por el antebrazo, para no estrujar la piel
        Quaternion resto = giroMano * Quaternion.Inverse(gira * giroMano0);
        float torsion = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(resto.x, resto.y, resto.z), eje), resto.w) * Mathf.Rad2Deg;
        torsion = Mathf.DeltaAngle(0f, torsion);

        _brazo.position = _cam.TransformPoint(hombro);
        _brazo.rotation = _cam.rotation * giroBrazo;
        _antebrazo.rotation = _cam.rotation * Quaternion.AngleAxis(torsion * 0.25f, eje) * giroAnte;
        if (_giro != null) _giro.rotation = _cam.rotation * Quaternion.AngleAxis(torsion * 0.35f, eje) * (aCamara * _giro.rotation);
        _mano.position = _cam.TransformPoint(mano);
        _mano.rotation = _cam.rotation * giroMano;
    }

    // ---------- Mano derecha ----------

    // El arma se queda en la derecha y se ladea para dejar sitio. El soporte tiene el
    // pivote metro y medio mas abajo: hay que girarlo alrededor de la mano, o el arma
    // saldria volando.
    private void ApartarArma(float peso)
    {
        _soporteGirado = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(3f, 5f, -9f), peso);
        Vector3 pivote = _soporte.InverseTransformPoint(_manoDerecha.position);
        _soporteMovido = new Vector3(0.045f, -0.03f, -0.02f) * peso +
                         _soporte.localRotation * (pivote - _soporteGirado * pivote);
        _soporte.localPosition += _soporteMovido;
        _soporte.localRotation = _soporte.localRotation * _soporteGirado;
    }
}
