using System.Collections.Generic;
using UnityEngine;

// Corta miembros de un enemigo: cabeza, brazos, piernas.
//
// COMO FUNCIONA
// Los "trozos" que se pueden cortar salen del ragdoll que ya tiene cada
// enemigo: cada hueso con Rigidbody es una pieza. Las del tronco (pelvis,
// columna, pecho: las que llevan a una bifurcacion) no se cortan; el resto si.
// No hay que marcar nada a mano en los modelos.
//
// Al cortar una pieza:
//   1. En la malla del cuerpo se quitan los triangulos que dependen de ese hueso
//      (y de sus hijos): se mira el peso de cada vertice en esos huesos.
//   2. Con esos mismos triangulos, "congelados" en la pose de este fotograma
//      (BakeMesh), se hace el trozo que sale volando con fisica.
//   3. El agujero se cierra con carne hecha a medida: se busca el borde por donde
//      se ha abierto la malla y se rellena, en el cuerpo y en el trozo. En medio
//      va el hueso (modelo de Blender). Y sangre y sonido.
//
// EN RED
// El que golpea elige que pieza ve bajo la hoja (ElegirPieza) y lo manda con el
// dano; el servidor lleva la vida de cada miembro y, si se agota o el golpe mata,
// avisa a todos para que cada maquina haga el corte (EnemyBehaviour.CortarRpc). Los trozos son solo
// visuales y locales: no son objetos de red.
//
// DOS CORTES
// El machete corta limpio. La escopeta arranca (desgarrado): el borde sale
// irregular, el hueso astillado, saltan grumos de carne y la cabeza revienta.
// Las heridas de bala estan en Desmembrable.Heridas.cs.
//
// CUANTA SANGRE (Opciones > General, cada jugador la suya: GameSettings.Gore)
// Alta: todo. Baja: se corta, pero sin heridas, chorros ni grumos. Nada: el
// enemigo pierde el miembro a efectos del juego (se arrastra, pega menos) pero
// no se ve ni corte ni sangre.
//
// No toca RagdollDeath: los colliders del miembro cortado se apagan desde aqui
// despues de que el ragdoll los encienda.
//
// Las mallas de los enemigos tienen que tener Read/Write activado en la
// importacion (lo hace Posuying > Gore > Montar recursos).
public enum TipoMiembro { Cabeza, Brazo, Pierna, Otro }

public partial class Desmembrable : MonoBehaviour
{
    private class Pieza
    {
        public TipoMiembro tipo;
        public int cadena;                 // miembro entero al que pertenece (indice de su primera pieza)
        public bool? tieneMalla;           // hay huesos (de IK) que no mueven nada
        public readonly List<SkinnedMeshRenderer> carnes = new List<SkinnedMeshRenderer>();
        public Transform hueso;            // la articulacion por donde se corta
        public Transform punta;            // hasta donde llega (null: se estima)
        public Transform huesoPadre;       // hueso del ragdoll del que cuelga
        public float radio;                // grosor, sacado del collider del ragdoll
        public readonly HashSet<Transform> subarbol = new HashSet<Transform>();
        public readonly List<int> hijas = new List<int>();
        public bool cortada;
    }

    private readonly List<Pieza> _piezas = new List<Pieza>();
    private SkinnedMeshRenderer[] _pieles;
    // La malla sin cortar de cada piel: las mascaras se guardan por ella
    private readonly Dictionary<SkinnedMeshRenderer, Mesh> _enteras = new Dictionary<SkinnedMeshRenderer, Mesh>();
    private readonly Dictionary<SkinnedMeshRenderer, Mesh> _copias = new Dictionary<SkinnedMeshRenderer, Mesh>();
    private readonly List<Collider> _collidersPorApagar = new List<Collider>();
    private RagdollDeath _ragdoll;
    private bool _preparado;

    // Por malla original y conjunto de huesos: que vertices son del trozo
    private static readonly Dictionary<string, bool[]> MascarasCache = new Dictionary<string, bool[]>();
    private static readonly HashSet<Mesh> AvisadasNoLegibles = new HashSet<Mesh>();
    private static readonly HashSet<string> EventosCargados = new HashSet<string>();

    public int NumeroPiezas { get { Preparar(); return _piezas.Count; } }

    /// <summary>El componente del enemigo, creandolo la primera vez.</summary>
    public static Desmembrable De(Component quien)
    {
        var d = quien.GetComponent<Desmembrable>();
        if (d == null) d = quien.gameObject.AddComponent<Desmembrable>();
        d.Preparar();
        return d;
    }

    // ------------------------------------------------------------------
    // PIEZAS
    // ------------------------------------------------------------------

    private void Preparar()
    {
        if (_preparado) return;
        _preparado = true;

        _ragdoll = GetComponent<RagdollDeath>();
        _pieles = GetComponentsInChildren<SkinnedMeshRenderer>(true);

        // Orden de GetComponentsInChildren: el mismo en todas las maquinas, asi
        // el numero de pieza que viaja por la red significa lo mismo en todas.
        var huesos = new List<Transform>();
        foreach (var rb in GetComponentsInChildren<Rigidbody>(true))
            if (rb.transform != transform) huesos.Add(rb.transform);
        var esHueso = new HashSet<Transform>(huesos);

        var padre = new Dictionary<Transform, Transform>();
        var hijos = new Dictionary<Transform, List<Transform>>();
        foreach (var t in huesos) hijos[t] = new List<Transform>();
        foreach (var t in huesos)
        {
            Transform p = t.parent;
            while (p != null && p != transform && !esHueso.Contains(p)) p = p.parent;
            if (p != null && esHueso.Contains(p)) { padre[t] = p; hijos[p].Add(t); }
        }

        // Tronco: las raices y todo lo que lleva hasta una bifurcacion
        var tronco = new HashSet<Transform>();
        foreach (var t in huesos)
        {
            if (!padre.ContainsKey(t)) tronco.Add(t);
            if (hijos[t].Count >= 2)
                for (Transform x = t; x != null; x = padre.TryGetValue(x, out var px) ? px : null)
                    tronco.Add(x);
        }

        foreach (var t in huesos)
        {
            if (tronco.Contains(t)) continue;
            var p = new Pieza { hueso = t, radio = Radio(t) };
            padre.TryGetValue(t, out p.huesoPadre);
            foreach (var x in t.GetComponentsInChildren<Transform>(true)) p.subarbol.Add(x);
            p.punta = hijos[t].Count == 1 ? hijos[t][0] : Lejano(t, p.radio);
            _piezas.Add(p);
        }
        for (int i = 0; i < _piezas.Count; i++)
            for (int j = 0; j < _piezas.Count; j++)
                if (i != j && _piezas[i].subarbol.Contains(_piezas[j].hueso))
                    _piezas[i].hijas.Add(j);

        // Cada miembro entero (brazo + antebrazo) es una cadena, y es del tipo que
        // diga el nombre de cualquiera de sus huesos
        for (int i = 0; i < _piezas.Count; i++)
        {
            _piezas[i].cadena = i;
            for (int j = 0; j < _piezas.Count; j++)
                if (_piezas[j].hijas.Contains(i) && _piezas[j].hijas.Count > _piezas[_piezas[i].cadena].hijas.Count)
                    _piezas[i].cadena = j;
        }
        for (int i = 0; i < _piezas.Count; i++) _piezas[i].tipo = TipoPorNombre(_piezas[i].hueso.name);
        for (int i = 0; i < _piezas.Count; i++)
            if (_piezas[i].tipo == TipoMiembro.Otro) _piezas[i].tipo = _piezas[_piezas[i].cadena].tipo;
    }

    private static TipoMiembro TipoPorNombre(string nombre)
    {
        string n = nombre.ToLowerInvariant();
        if (n.Contains("head") || n.Contains("skull") || n.Contains("neck")) return TipoMiembro.Cabeza;
        if (n.Contains("leg") || n.Contains("thigh") || n.Contains("calf") || n.Contains("shin") ||
            n.Contains("knee") || n.Contains("foot")) return TipoMiembro.Pierna;
        if (n.Contains("arm") || n.Contains("hand") || n.Contains("elbow")) return TipoMiembro.Brazo;
        return TipoMiembro.Otro;
    }

    // ------------------------------------------------------------------
    // MIEMBROS: lo que le queda al enemigo
    // ------------------------------------------------------------------

    public class Miembro
    {
        public Transform raiz, medio, punta;    // hombro, codo, mano (medio puede faltar)
        public bool perdido;                    // le falta algun trozo
    }

    public List<Miembro> Miembros(TipoMiembro tipo)
    {
        Preparar();
        var lista = new List<Miembro>();
        for (int i = 0; i < _piezas.Count; i++)
        {
            var p = _piezas[i];
            if (p.cadena != i || p.tipo != tipo || !TieneMalla(p)) continue;
            var m = new Miembro { raiz = p.hueso, punta = p.punta, perdido = p.cortada };
            foreach (int h in p.hijas)
            {
                m.perdido |= _piezas[h].cortada;
                if (m.medio == null) { m.medio = _piezas[h].hueso; m.punta = _piezas[h].punta; }
            }
            lista.Add(m);
        }
        return lista;
    }

    /// <summary>Velocidad que le queda (1 = entero).</summary>
    public float FactorVelocidad { get; private set; } = 1f;
    /// <summary>Dano que le queda a sus golpes (1 = entero).</summary>
    public float FactorDano { get; private set; } = 1f;
    /// <summary>Ha perdido todos los brazos.</summary>
    public bool SinBrazos { get; private set; }
    /// <summary>Va a rastras por el suelo.</summary>
    public bool Arrastra { get; private set; }

    private void ActualizarFactores()
    {
        var ajustes = AjustesGore.Cargar();
        float piernas = ParteperdidaDe(TipoMiembro.Pierna), brazos = ParteperdidaDe(TipoMiembro.Brazo);
        // La primera pierna es la que mas se nota
        FactorVelocidad = Mathf.Lerp(1f, ajustes.velocidadSinPiernas, Mathf.Sqrt(piernas));
        FactorDano = Mathf.Lerp(1f, ajustes.danoSinBrazos, brazos);
        SinBrazos = brazos >= 1f;
        if (piernas > 0f && !Arrastra && (_ragdoll == null || !_ragdoll.EstaMuerto))
            Arrastra = Arrastrarse.Empezar(this) != null;
    }

    private float ParteperdidaDe(TipoMiembro tipo)
    {
        var todos = Miembros(tipo);
        if (todos.Count == 0) return 0f;
        int n = 0;
        foreach (var m in todos) if (m.perdido) n++;
        return (float)n / todos.Count;
    }

    public bool SePuedeCortar(int indice)
    {
        Preparar();
        return AjustesGore.Cargar().activo && indice >= 0 && indice < _piezas.Count && !_piezas[indice].cortada;
    }

    public TipoMiembro Tipo(int indice) { return _piezas[indice].tipo; }

    private bool TieneMalla(Pieza p)
    {
        if (p.tieneMalla.HasValue) return p.tieneMalla.Value;
        bool hay = false;
        foreach (var piel in _pieles)
        {
            if (hay) break;
            if (piel == null || piel.sharedMesh == null || !piel.sharedMesh.isReadable) continue;
            var enTrozo = HuesosDentro(piel, p, out bool alguno);
            if (alguno) hay = System.Array.IndexOf(Mascara(Entera(piel), enTrozo), true) >= 0;
        }
        p.tieneMalla = hay;
        return hay;
    }

    private Mesh Entera(SkinnedMeshRenderer piel)
    {
        if (!_enteras.TryGetValue(piel, out var m)) _enteras[piel] = m = piel.sharedMesh;
        return m;
    }

    private static bool[] HuesosDentro(SkinnedMeshRenderer piel, Pieza p, out bool alguno)
    {
        var huesos = piel.bones;
        var dentro = new bool[huesos.Length];
        alguno = false;
        for (int k = 0; k < huesos.Length; k++)
        {
            dentro[k] = huesos[k] != null && p.subarbol.Contains(huesos[k]);
            alguno |= dentro[k];
        }
        return dentro;
    }

    // Grosor del miembro: el radio de su collider de ragdoll, en metros
    private static float Radio(Transform t)
    {
        float s = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z));
        float r = 0.08f;
        var c = t.GetComponent<Collider>();
        if (c is CapsuleCollider cap) r = cap.radius * s;
        else if (c is SphereCollider esf) r = esf.radius * s;
        else if (c is BoxCollider caja)
        {
            Vector3 l = Vector3.Scale(caja.size, t.lossyScale);
            float[] d = { Mathf.Abs(l.x), Mathf.Abs(l.y), Mathf.Abs(l.z) };
            System.Array.Sort(d);
            r = d[1] * 0.5f;
        }
        return Mathf.Clamp(r, 0.03f, 0.25f);
    }

    // Para la cabeza, la mano o el pie: el descendiente mas lejano (sin pasarse:
    // un arma en la mano no cuenta como brazo)
    private static Transform Lejano(Transform t, float radio)
    {
        Transform mejor = null;
        float d2 = 0f, tope = Mathf.Max(0.5f, radio * 8f);
        foreach (var x in t.GetComponentsInChildren<Transform>(true))
        {
            float d = (x.position - t.position).sqrMagnitude;
            if (d > d2 && d < tope * tope) { d2 = d; mejor = x; }
        }
        return mejor;
    }

    private Vector3 PosPunta(Pieza p)
    {
        if (p.punta != null && (p.punta.position - p.hueso.position).sqrMagnitude > 0.0004f)
            return p.punta.position;
        Vector3 dir = p.huesoPadre != null ? (p.hueso.position - p.huesoPadre.position) : Vector3.up;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up;
        return p.hueso.position + dir.normalized * p.radio * 2.5f;
    }

    // ------------------------------------------------------------------
    // ELEGIR (en la maquina de quien golpea)
    // ------------------------------------------------------------------

    /// <summary>
    /// Pieza que se lleva un tajo, o -1 si no pasa por ningun miembro (al pecho,
    /// por ejemplo). La hoja barre un arco en la direccion 'barrido', centrado en
    /// la mira. Gana lo que esta mas cerca de la mira y mas cruzado a la hoja.
    /// 'calidad' (0,3 a 1): lo limpio que entra. Un tajo de lado corta bien un
    /// cuello o una pierna; uno de arriba abajo, un brazo estirado.
    /// </summary>
    public int ElegirPieza(Vector3 origen, Vector3 dir, Vector3 barrido, float alcance, out float calidad)
    {
        Preparar();
        calidad = 1f;
        var ajustes = AjustesGore.Cargar();
        if (!ajustes.activo) return -1;
        dir.Normalize();
        barrido = Vector3.ProjectOnPlane(barrido, dir).normalized;
        Vector3 ejeGiro = Vector3.Cross(dir, barrido);

        const int pasos = 4;    // rayos a cada lado de la mira
        int mejor = -1;
        float mejorNota = float.MaxValue;
        for (int i = 0; i < _piezas.Count; i++)
        {
            var p = _piezas[i];
            if (p.cortada) continue;
            Vector3 a = p.hueso.position, b = PosPunta(p);
            float cruzado = barrido == Vector3.zero ? 1f : Vector3.Cross((b - a).normalized, barrido).magnitude;
            for (int k = -pasos; k <= pasos; k++)
            {
                if (k != 0 && barrido == Vector3.zero) continue;
                float lejos = Mathf.Abs(k) / (float)pasos;
                Vector3 d = Quaternion.AngleAxis(k * ajustes.arcoTajo / pasos, ejeGiro) * dir;
                float fuera = Mathf.Max(0f, DistanciaRayoSegmento(origen, d, alcance, a, b) - p.radio);
                // La mira perdona un poco; los lados del tajo, no
                float margen = k == 0 ? ajustes.margenApunte : 0.02f;
                if (fuera > margen) continue;
                float nota = fuera / Mathf.Max(0.01f, ajustes.margenApunte) * 0.5f + lejos * 0.8f + (1f - cruzado) * 0.5f;
                if (nota >= mejorNota || !TieneMalla(p)) continue;
                mejorNota = nota;
                mejor = i;
                calidad = Mathf.Lerp(0.3f, 1f, cruzado * cruzado);
            }
        }
        return mejor;
    }

    // Distancia minima entre el rayo [o, o + d*L] y el segmento [a, b]
    private static float DistanciaRayoSegmento(Vector3 o, Vector3 d, float L, Vector3 a, Vector3 b)
    {
        Vector3 u = d * L, v = b - a, w = o - a;
        float A = Vector3.Dot(u, u), B = Vector3.Dot(u, v), C = Vector3.Dot(v, v);
        float D = Vector3.Dot(u, w), E = Vector3.Dot(v, w);
        float den = A * C - B * B;
        float s = den > 1e-8f ? Mathf.Clamp01((B * E - C * D) / den) : 0f;
        float t = C > 1e-8f ? Mathf.Clamp01((B * s + E) / C) : 0f;
        // Recalcular s con t ya acotado
        s = A > 1e-8f ? Mathf.Clamp01((B * t - D) / A) : 0f;
        return ((o + u * s) - (a + v * t)).magnitude;
    }

    // ------------------------------------------------------------------
    // CORTAR (en todas las maquinas)
    // ------------------------------------------------------------------

    /// <summary>
    /// Deja al enemigo sin las piezas de la mascara, sin trozos ni sangre: para
    /// quien entra en la partida cuando ya se han cortado.
    /// </summary>
    public void AplicarMascara(int mascara, int desgarradas = 0)
    {
        Preparar();
        // De la punta hacia dentro, como se fueron cortando
        for (int i = _piezas.Count - 1; i >= 0; i--)
            if ((mascara & (1 << i)) != 0) Cortar(i, Vector3.zero, false, (desgarradas & (1 << i)) != 0);
    }

    public void Cortar(int indice, Vector3 direccionGolpe, bool conEfectos = true, bool desgarrado = false)
    {
        Preparar();
        var ajustes = AjustesGore.Cargar();
        if (!ajustes.activo || indice < 0 || indice >= _piezas.Count) return;
        var p = _piezas[indice];
        if (p.cortada) return;
        p.cortada = true;

        if (GameSettings.Gore <= 0)
        {
            foreach (int h in p.hijas) _piezas[h].cortada = true;
            ActualizarFactores();
            return;
        }
        _desgarrado = desgarrado;

        Vector3 junta = p.hueso.position;
        Vector3 punta = PosPunta(p);
        Vector3 eje = (punta - junta).sqrMagnitude > 1e-6f ? (punta - junta).normalized : Vector3.up;
        Vector3 golpe = direccionGolpe.sqrMagnitude > 1e-6f ? direccionGolpe.normalized : -transform.forward;

        // Lo que llevaba el hueso si el ragdoll ya va suelto
        var rbHueso = p.hueso.GetComponent<Rigidbody>();
        Vector3 velocidad = rbHueso != null && !rbHueso.isKinematic ? rbHueso.linearVelocity : Vector3.zero;

        var trozo = new GameObject("Trozo_" + p.hueso.name);
        trozo.layer = p.hueso.gameObject.layer;
        trozo.transform.SetPositionAndRotation(junta, Quaternion.FromToRotation(Vector3.up, eje));
        var datos = trozo.AddComponent<TrozoGore>();

        int caras = 0;
        _hayCorte = false;
        _perimetroCorte = 0f;
        foreach (var piel in _pieles) caras += CortarPiel(piel, p, eje, trozo.transform, datos);

        // El hueso va en el centro de la abertura de verdad (la mas grande, por si
        // la ropa deja otras), no en la articulacion: los pesos de los huesos no
        // cortan justo por ella.
        Vector3 centroCorte = _hayCorte ? _centroCorte : junta;
        float radioCorte = _hayCorte ? Mathf.Clamp(_radioCorte, 0.02f, p.radio * 1.2f) : p.radio * 0.8f;
        float diametro = radioCorte * 2f * ajustes.escalaMunon;

        // Si a este miembro ya le faltaba la punta, su carne se va con el trozo
        foreach (int h in p.hijas)
        {
            foreach (var carneVieja in _piezas[h].carnes) PasarAlTrozo(carneVieja, trozo.transform, datos);
            _piezas[h].carnes.Clear();
            _piezas[h].cortada = true;
        }

        // Lo rigido que cuelga del miembro (sombrero, casco...) se va con el
        foreach (var r in p.hueso.GetComponentsInChildren<MeshRenderer>(true))
            r.transform.SetParent(trozo.transform, true);

        // La cabeza no vuela entera con un escopetazo: revienta
        bool revienta = desgarrado && p.tipo == TipoMiembro.Cabeza;
        var tapon = desgarrado && ajustes.munonDesgarrado != null ? ajustes.munonDesgarrado : ajustes.munonLimpio;

        if (!conEfectos || revienta || (caras == 0 && trozo.transform.childCount == 0))
        {
            trozo.SetActive(false);
            Destroy(trozo);
        }
        else
        {
            // Caja y no capsula: una capsula tumbada rueda sin freno por el suelo
            // (PhysX no tiene resistencia a la rodadura) y el brazo acababa a 20 m
            float largo = Mathf.Max(p.radio * 2f, Vector3.Distance(junta, punta));
            var caja = trozo.AddComponent<BoxCollider>();
            caja.size = new Vector3(p.radio * 1.8f, largo + p.radio * 0.5f, p.radio * 1.8f);
            caja.center = new Vector3(0f, largo * 0.5f, 0f);

            var rb = trozo.AddComponent<Rigidbody>();
            rb.mass = Mathf.Clamp(ajustes.densidad * Mathf.PI * p.radio * p.radio * largo, 0.5f, 8f);
            rb.linearDamping = 0.3f;
            rb.angularDamping = 1.5f;
            rb.maxDepenetrationVelocity = 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = velocidad + golpe * ajustes.impulso * (desgarrado ? 1.6f : 1f) + Vector3.up * ajustes.impulsoArriba;
            rb.angularVelocity = Random.insideUnitSphere * ajustes.giro;

            datos.Registrar(ajustes);
            Poner(tapon, trozo.transform, centroCorte, -eje, diametro);
        }

        // Munon y chorro en el cuerpo, colgando del hueso que queda
        Transform cuerpo = p.hueso.parent != null ? p.hueso.parent : transform;
        var munon = Poner(tapon, cuerpo, centroCorte, eje, diametro);
        if (conEfectos)
        {
            bool alta = GameSettings.Gore >= 2;
            if (alta) Efecto(ajustes.sangreMunon, centroCorte, Quaternion.LookRotation(eje), munon != null ? munon.transform : cuerpo);
            Efecto(ajustes.sangreCorte, centroCorte, Quaternion.LookRotation(golpe), null);
            if (alta && desgarrado)
            {
                Vector3 centro = revienta ? Vector3.Lerp(junta, punta, 0.5f) : centroCorte;
                if (revienta) Efecto(ajustes.sangreCorte, centro, Quaternion.LookRotation(eje), null);
                Grumos(ajustes, revienta ? ajustes.grumosCabeza : ajustes.grumos, centro, golpe, p.radio);
            }
            Sonar(ajustes.eventoCorte, centroCorte);
        }

        // El miembro cortado sigue en el esqueleto (invisible): que no choque
        foreach (var c in p.hueso.GetComponentsInChildren<Collider>(true)) _collidersPorApagar.Add(c);
        ApagarColliders();
        ActualizarFactores();
    }

    // La carne de un corte anterior, congelada como esta y pegada al trozo
    private static void PasarAlTrozo(SkinnedMeshRenderer carne, Transform trozo, TrozoGore datos)
    {
        if (carne == null) return;
        var malla = new Mesh { name = "Carne vieja" };
        carne.BakeMesh(malla, false);
        datos.mallas.Add(malla);
        var go = new GameObject("Carne");
        go.layer = trozo.gameObject.layer;
        go.transform.SetPositionAndRotation(carne.transform.position, carne.transform.rotation);
        go.transform.SetParent(trozo, true);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        go.AddComponent<MeshRenderer>().sharedMaterial = carne.sharedMaterial;
        Destroy(carne.gameObject);
    }

    // La abertura mas grande del corte en curso, en el mundo
    private bool _hayCorte, _desgarrado;
    private float _perimetroCorte, _radioCorte;
    private Vector3 _centroCorte;
    private readonly List<Mesh> _tapones = new List<Mesh>();

    private int CortarPiel(SkinnedMeshRenderer piel, Pieza p, Vector3 eje, Transform trozo, TrozoGore datos)
    {
        if (piel == null || !piel.enabled || !piel.gameObject.activeInHierarchy) return 0;
        Mesh original = piel.sharedMesh;
        if (original == null) return 0;
        Mesh entera = Entera(piel);
        if (_copias.TryGetValue(piel, out var propia)) original = propia;
        if (!original.isReadable)
        {
            if (AvisadasNoLegibles.Add(original))
                Debug.LogWarning("[Gore] La malla '" + original.name + "' no tiene Read/Write: no se puede cortar. " +
                                 "Usa Posuying > Gore > Montar recursos.", this);
            return 0;
        }

        var enTrozo = HuesosDentro(piel, p, out bool alguno);
        if (!alguno) return 0;

        bool[] delTrozo = Mascara(entera, enTrozo, _desgarrado);

        // La pose de ahora, antes de tocar nada
        var horneada = new Mesh();
        piel.BakeMesh(horneada, false);
        var posiciones = horneada.vertices;
        var normales = horneada.normals;
        var uvs = original.uv;

        if (propia == null)
        {
            propia = Instantiate(original);
            propia.name = original.name + " (cortada)";
            _copias[piel] = propia;
        }

        int subs = propia.subMeshCount, total = 0;
        var trisTrozo = new List<int>[subs];
        var mapa = new Dictionary<int, int>();
        var nPos = new List<Vector3>();
        var nNor = new List<Vector3>();
        var nUv = new List<Vector2>();
        // Aristas del borde: las comparten un triangulo que se va y otro que se
        // queda. Solo pueden estar en triangulos con vertices de los dos lados.
        var aristasVan = new List<Vector2Int>();
        var aristasQuedan = new List<Vector2Int>();
        for (int s = 0; s < subs; s++)
        {
            var tris = propia.GetTriangles(s);
            var quedan = new List<int>(tris.Length);
            trisTrozo[s] = new List<int>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                int n = (delTrozo[a] ? 1 : 0) + (delTrozo[b] ? 1 : 0) + (delTrozo[c] ? 1 : 0);
                if (n >= 2)
                {
                    trisTrozo[s].Add(Mapear(a)); trisTrozo[s].Add(Mapear(b)); trisTrozo[s].Add(Mapear(c));
                    if (n == 2) Mixtas(aristasVan, a, b, c);
                    total++;
                }
                else
                {
                    quedan.Add(a); quedan.Add(b); quedan.Add(c);
                    if (n == 1) Mixtas(aristasQuedan, a, b, c);
                }
            }
            propia.SetTriangles(quedan, s, false);
        }
        piel.sharedMesh = propia;

        void Mixtas(List<Vector2Int> lista, int a, int b, int c)
        {
            if (delTrozo[a] != delTrozo[b]) lista.Add(new Vector2Int(a, b));
            if (delTrozo[b] != delTrozo[c]) lista.Add(new Vector2Int(b, c));
            if (delTrozo[c] != delTrozo[a]) lista.Add(new Vector2Int(c, a));
        }

        int Mapear(int v)
        {
            if (mapa.TryGetValue(v, out int nuevo)) return nuevo;
            nuevo = nPos.Count;
            mapa[v] = nuevo;
            nPos.Add(posiciones[v]);
            if (normales != null && v < normales.Length) nNor.Add(normales[v]);
            if (uvs != null && v < uvs.Length) nUv.Add(uvs[v]);
            return nuevo;
        }

        Destroy(horneada);
        if (total == 0) return 0;

        var malla = new Mesh { name = "Trozo " + original.name };
        if (nPos.Count > 65000) malla.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        malla.SetVertices(nPos);
        if (nNor.Count == nPos.Count) malla.SetNormals(nNor);
        if (nUv.Count == nPos.Count) malla.SetUVs(0, nUv);
        malla.subMeshCount = subs;
        for (int s = 0; s < subs; s++) malla.SetTriangles(trisTrozo[s], s, false);
        malla.RecalculateBounds();
        if (nNor.Count != nPos.Count) malla.RecalculateNormals();
        datos.mallas.Add(malla);

        // BakeMesh sin "useScale": los vertices ya estan en metros, en el espacio de
        // la piel. El objeto va en su posicion y giro, con escala 1.
        var go = new GameObject(piel.name);
        go.layer = trozo.gameObject.layer;
        go.transform.SetPositionAndRotation(piel.transform.position, piel.transform.rotation);
        go.transform.SetParent(trozo, true);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = piel.sharedMaterials;

        RepartirHeridas(piel, delTrozo, posiciones, normales, go.transform, datos);
        Tapar(piel, p, original, posiciones, enTrozo, aristasVan, aristasQuedan, eje, go.transform, datos);
        return total;
    }

    // ------------------------------------------------------------------
    // CARNE: cierra la abertura
    // ------------------------------------------------------------------

    // Una abertura: un borde continuo (el cuello, y aparte el de la camisa...)
    private class Abertura
    {
        public readonly List<Vector2Int> cuerpo = new List<Vector2Int>();   // aristas vistas desde lo que queda
        public readonly List<Vector2Int> trozo = new List<Vector2Int>();    // y desde lo que se va
        public Vector3 centro;
        public float perimetro, radio;
    }

    private void Tapar(SkinnedMeshRenderer piel, Pieza p, Mesh original, Vector3[] posiciones, bool[] enTrozo,
                       List<Vector2Int> van, List<Vector2Int> quedan, Vector3 eje, Transform objetoTrozo, TrozoGore datos)
    {
        // En las costuras de la textura hay vertices repetidos en el mismo sitio:
        // cuentan como uno solo
        var sitios = new Dictionary<Vector3Int, int>();
        var soldado = new Dictionary<int, int>();
        int Soldar(int v)
        {
            if (soldado.TryGetValue(v, out int id)) return id;
            var clave = Vector3Int.RoundToInt(posiciones[v] * 10000f);
            if (!sitios.TryGetValue(clave, out id)) { id = sitios.Count; sitios[clave] = id; }
            soldado[v] = id;
            return id;
        }
        Vector2Int Clave(Vector2Int e)
        {
            int a = Soldar(e.x), b = Soldar(e.y);
            return a < b ? new Vector2Int(a, b) : new Vector2Int(b, a);
        }

        var porClave = new Dictionary<Vector2Int, Vector2Int>();
        foreach (var e in quedan) porClave[Clave(e)] = e;

        // Juntar las aristas que se tocan
        var raiz = new Dictionary<int, int>();
        int Raiz(int x)
        {
            if (!raiz.ContainsKey(x)) raiz[x] = x;
            while (raiz[x] != x) { raiz[x] = raiz[raiz[x]]; x = raiz[x]; }
            return x;
        }
        var borde = new List<KeyValuePair<Vector2Int, Vector2Int>>();
        foreach (var e in van)
        {
            var k = Clave(e);
            if (!porClave.TryGetValue(k, out var otra)) continue;
            porClave.Remove(k);
            borde.Add(new KeyValuePair<Vector2Int, Vector2Int>(e, otra));
            raiz[Raiz(k.x)] = Raiz(k.y);
        }
        if (borde.Count == 0) return;

        var aberturas = new Dictionary<int, Abertura>();
        foreach (var par in borde)
        {
            int id = Raiz(Soldar(par.Key.x));
            if (!aberturas.TryGetValue(id, out var ab)) aberturas[id] = ab = new Abertura();
            ab.trozo.Add(par.Key);
            ab.cuerpo.Add(par.Value);
        }

        Quaternion giro = piel.transform.rotation;
        Vector3 ejeLocal = Quaternion.Inverse(giro) * eje;
        var buenas = new List<Abertura>();
        foreach (var ab in aberturas.Values)
        {
            if (ab.cuerpo.Count < 3) continue;
            foreach (var e in ab.cuerpo)
            {
                float l = Vector3.Distance(posiciones[e.x], posiciones[e.y]);
                ab.centro += (posiciones[e.x] + posiciones[e.y]) * (0.5f * l);
                ab.perimetro += l;
            }
            if (ab.perimetro < 0.01f) continue;
            ab.centro /= ab.perimetro;
            foreach (var e in ab.cuerpo)
                ab.radio += Vector3.ProjectOnPlane(posiciones[e.x] - ab.centro, ejeLocal).magnitude / ab.cuerpo.Count;
            buenas.Add(ab);
            if (ab.perimetro > _perimetroCorte)
            {
                _hayCorte = true;
                _perimetroCorte = ab.perimetro;
                _centroCorte = piel.transform.position + giro * ab.centro;
                _radioCorte = ab.radio;
            }
        }
        var material = AjustesGore.Cargar().carne;
        if (buenas.Count == 0 || material == null) return;

        // --- En el trozo: malla fija, en el mismo espacio que su piel ---
        var pos = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();
        var origen = new List<int>();
        foreach (var ab in buenas) Rellenar(ab, ab.trozo, posiciones, Soldar, -ejeLocal, pos, uv, tris, origen);
        var fija = new Mesh { name = "Carne trozo" };
        fija.SetVertices(pos);
        fija.SetUVs(0, uv);
        fija.SetTriangles(tris, 0);
        fija.RecalculateNormals();
        datos.mallas.Add(fija);
        var goT = new GameObject("Carne");
        goT.layer = objetoTrozo.gameObject.layer;
        goT.transform.SetParent(objetoTrozo, false);
        goT.AddComponent<MeshFilter>().sharedMesh = fija;
        goT.AddComponent<MeshRenderer>().sharedMaterial = material;

        // --- En el cuerpo: malla con huesos, para que siga a la piel al caer ---
        // El borde lleva los mismos pesos que la piel; el interior va fijo al
        // hueso del que colgaba el miembro.
        var huesos = piel.bones;
        var bind = original.bindposes;
        var pesos = original.boneWeights;
        var vertices = original.vertices;
        int soporte = -1;
        for (Transform t = p.hueso.parent; t != null && soporte < 0; t = t.parent)
            soporte = System.Array.IndexOf(huesos, t);
        if (soporte < 0 || soporte >= bind.Length || enTrozo[soporte]) return;

        pos.Clear(); uv.Clear(); tris.Clear(); origen.Clear();
        foreach (var ab in buenas) Rellenar(ab, ab.cuerpo, posiciones, Soldar, ejeLocal, pos, uv, tris, origen);

        // De la pose de ahora a la pose de reposo de la malla
        Matrix4x4 aReposo = (huesos[soporte].localToWorldMatrix * bind[soporte]).inverse *
                            Matrix4x4.TRS(piel.transform.position, giro, Vector3.one);
        var w = new BoneWeight[pos.Count];
        for (int i = 0; i < pos.Count; i++)
        {
            if (origen[i] >= 0)
            {
                pos[i] = vertices[origen[i]];
                w[i] = pesos[origen[i]];
            }
            else
            {
                pos[i] = aReposo.MultiplyPoint3x4(pos[i]);
                w[i] = new BoneWeight { boneIndex0 = soporte, weight0 = 1f };
            }
        }
        var viva = new Mesh { name = "Carne cuerpo" };
        viva.SetVertices(pos);
        viva.SetUVs(0, uv);
        viva.SetTriangles(tris, 0);
        viva.RecalculateNormals();
        viva.boneWeights = w;
        viva.bindposes = bind;
        _tapones.Add(viva);

        var goC = new GameObject("Carne");
        goC.layer = piel.gameObject.layer;
        goC.transform.SetParent(piel.transform, false);
        var smr = goC.AddComponent<SkinnedMeshRenderer>();
        smr.bones = huesos;
        smr.rootBone = piel.rootBone;
        smr.sharedMesh = viva;
        smr.localBounds = piel.localBounds;
        smr.updateWhenOffscreen = piel.updateWhenOffscreen;
        smr.sharedMaterial = material;
        p.carnes.Add(smr);
    }

    // Rellena una abertura: del borde a un anillo a medio camino, y de ahi al
    // centro, un poco abombado. 'origen' dice de que vertice de la piel sale cada
    // uno (-1: inventado).
    private static void Rellenar(Abertura ab, List<Vector2Int> aristas, Vector3[] posiciones, System.Func<int, int> soldar,
                                 Vector3 fuera, List<Vector3> pos, List<Vector2> uv, List<int> tris, List<int> origen)
    {
        const float metrosPorTextura = 0.15f;
        Vector3 ux = Vector3.Cross(fuera, Mathf.Abs(fuera.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 uy = Vector3.Cross(fuera, ux);
        int Nuevo(Vector3 v, int de)
        {
            pos.Add(v);
            origen.Add(de);
            Vector3 rel = v - ab.centro;
            uv.Add(new Vector2(Vector3.Dot(rel, ux), Vector3.Dot(rel, uy)) / metrosPorTextura);
            return pos.Count - 1;
        }

        int centro = Nuevo(ab.centro + fuera * ab.radio * 0.18f, -1);
        var bordes = new Dictionary<int, Vector2Int>();     // sitio -> (vertice del borde, del anillo)
        Vector2Int Par(int v)
        {
            int id = soldar(v);
            if (bordes.TryGetValue(id, out var par)) return par;
            Vector3 q = posiciones[v];
            float bulto = (Mathf.PerlinNoise(q.x * 60f + 7.3f, (q.y + q.z) * 60f + 3.1f) - 0.5f) * 0.2f;
            Vector3 medio = Vector3.Lerp(q, ab.centro, 0.5f) + fuera * ab.radio * (0.12f + bulto);
            par = new Vector2Int(Nuevo(q, v), Nuevo(medio, -1));
            bordes[id] = par;
            return par;
        }
        foreach (var e in aristas)
        {
            // Al reves que el triangulo de la piel que la comparte: asi las dos
            // caras miran hacia fuera
            var a = Par(e.y);
            var b = Par(e.x);
            tris.Add(a.x); tris.Add(b.x); tris.Add(b.y);
            tris.Add(a.x); tris.Add(b.y); tris.Add(a.y);
            tris.Add(a.y); tris.Add(b.y); tris.Add(centro);
        }
    }

    // Vertices que pertenecen al trozo: los que pesan al menos la mitad en sus huesos.
    // Desgarrado, el limite baila: el borde sale a jirones. El ruido sale del punto
    // de la malla, asi que es el mismo en todas las maquinas.
    private static bool[] Mascara(Mesh malla, bool[] enTrozo, bool desgarrado = false)
    {
        var clave = new System.Text.StringBuilder(malla.GetInstanceID().ToString());
        for (int k = 0; k < enTrozo.Length; k++) if (enTrozo[k]) clave.Append(',').Append(k);
        if (desgarrado) clave.Append('d');
        string c = clave.ToString();
        if (MascarasCache.TryGetValue(c, out var hecha)) return hecha;

        var pesos = malla.boneWeights;
        var res = new bool[malla.vertexCount];
        var pos = desgarrado ? malla.vertices : null;
        // El tamano de la malla da la escala del ruido, venga en cm o en m
        float grano = 45f / Mathf.Max(1e-5f, malla.bounds.size.magnitude);
        for (int v = 0; v < pesos.Length && v < res.Length; v++)
        {
            var w = pesos[v];
            float suma = 0f;
            if (Dentro(enTrozo, w.boneIndex0)) suma += w.weight0;
            if (Dentro(enTrozo, w.boneIndex1)) suma += w.weight1;
            if (Dentro(enTrozo, w.boneIndex2)) suma += w.weight2;
            if (Dentro(enTrozo, w.boneIndex3)) suma += w.weight3;
            float limite = 0.5f;
            if (desgarrado)
            {
                Vector3 q = pos[v] * grano;
                limite += (Mathf.PerlinNoise(q.x + q.z * 0.7f + 113f, q.y - q.z * 0.6f + 57f) - 0.5f) * 1.1f;
                limite = Mathf.Clamp(limite, 0.08f, 0.92f);
            }
            res[v] = suma >= limite;
        }
        MascarasCache[c] = res;
        return res;
    }

    private static bool Dentro(bool[] m, int i) => i >= 0 && i < m.Length && m[i];

    // Hueso del munon: su +Y mira hacia fuera del corte; mide 'diametro' metros
    private static GameObject Poner(GameObject prefab, Transform padre, Vector3 pos, Vector3 haciaFuera, float diametro)
    {
        if (prefab == null) return null;
        var go = Instantiate(prefab, pos, Quaternion.FromToRotation(Vector3.up, haciaFuera));
        go.transform.localScale = Vector3.one * diametro;
        go.transform.SetParent(padre, true);
        return go;
    }

    // Pedazos de carne que saltan al arrancar un miembro
    private static void Grumos(AjustesGore ajustes, int cuantos, Vector3 centro, Vector3 golpe, float radio)
    {
        if (ajustes.grumo == null) return;
        for (int i = 0; i < cuantos; i++)
        {
            Vector3 fuera = Random.insideUnitSphere;
            var go = Instantiate(ajustes.grumo, centro + fuera * radio * 0.6f, Random.rotation);
            go.transform.localScale = Vector3.Scale(Vector3.one * Random.Range(0.6f, 1.5f),
                new Vector3(Random.Range(0.7f, 1.3f), Random.Range(0.6f, 1f), Random.Range(0.7f, 1.3f)));
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = golpe * Random.Range(1.5f, 5f) + fuera * 2.2f + Vector3.up * Random.Range(0.5f, 2.5f);
                rb.angularVelocity = Random.insideUnitSphere * 15f;
            }
            Destroy(go, ajustes.vidaTrozo * Random.Range(0.4f, 0.7f));
        }
    }

    private static void Efecto(GameObject prefab, Vector3 pos, Quaternion giro, Transform padre)
    {
        if (prefab == null) return;
        var go = Instantiate(prefab, pos, giro);
        if (padre != null) go.transform.SetParent(padre, true);
        // Por si el prefab no se borra solo al acabar
        Destroy(go, 8f);
    }

    private static void Sonar(string evento, Vector3 pos)
    {
        if (string.IsNullOrEmpty(evento) || !AkUnitySoundEngine.IsInitialized()) return;
        // Bancos automaticos: posteando por nombre hay que cargarlo y prepararlo
        if (EventosCargados.Add(evento))
        {
            AkBankManager.LoadBank(evento, false, false, AkBankTypeEnum.AkBankType_Event);
            AkUnitySoundEngine.PrepareEvent(AkPreparationType.Preparation_Load, new[] { evento }, 1);
        }
        var go = new GameObject("Sonido_Corte");
        go.transform.position = pos;
        go.AddComponent<AkGameObj>();
        AkUnitySoundEngine.PostEvent(evento, go);
        Destroy(go, 3f);
    }

    // ------------------------------------------------------------------

    private void ApagarColliders()
    {
        foreach (var c in _collidersPorApagar) if (c != null) c.enabled = false;
    }

    private void LateUpdate()
    {
        if (_collidersPorApagar.Count == 0) return;
        ApagarColliders();
        // RagdollDeath los enciende al soltar el cuerpo: se siguen apagando hasta
        // que eso ya ha pasado
        if (_ragdoll == null || _ragdoll.EnRagdoll) _collidersPorApagar.Clear();
    }

    private void OnDestroy()
    {
        foreach (var m in _copias.Values) if (m != null) Destroy(m);
        foreach (var m in _tapones) if (m != null) Destroy(m);
        foreach (var h in _heridas) foreach (var c in h.capas) if (c.malla != null) Destroy(c.malla);
    }
}
