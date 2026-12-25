using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

// Director de los enemigos ESPECIALES (Acechador, Garrador, Nemesis, Cobarde,
// Tanque, Hunter, PsychoKiller, Alertador), aparte de la horda.
//
// Cada entrada de "tipos" funciona como un director propio para ese enemigo:
// en que tercio sale, cuantos puede haber a la vez, cuantos en total, cada
// cuanto repone y con cuanta vida. La horda (HordeDirector) sigue con los
// comunes; este no la toca.
//
// En HISTORIA, con las hordas por rachas, no van por su cuenta: vienen uno o
// dos con cada horda (TraerConHorda). Los relojes de cada tipo solo se usan en
// Arcade o con las rachas desactivadas.
//
// Como la horda:
//   - solo en el SERVIDOR y solo con la partida empezada;
//   - salen de los EnemySpawnPoint DEL TERCIO de esa entrada, fuera de la vista
//     de todos y con ruta hasta algun jugador;
//   - se retiran (sin cadaver ni botin) cuando el equipo deja atras su tercio,
//     siempre que nadie los este viendo.
//
// PROVISIONAL: va por tercios del mapa actual. Cuando lleguen los niveles
// finales (o mapas procedurales) se cambia "en que tercio estamos" por "en que
// nivel estamos"; el resto (topes, ritmo, colocacion) deberia servir igual.
public class DirectorEspeciales : MonoBehaviour
{
    [System.Serializable]
    public class TipoEspecial
    {
        [Tooltip("Solo para leerlo en el Inspector")]
        public string nombre;
        public EnemyBehaviour prefab;
        [Tooltip("Tercio (1, 2 o 3) en el que aparece")]
        [Range(1, 3)] public int tercio = 1;
        [Tooltip("Cuantos puede haber vivos a la vez (con un jugador)")]
        public int maxVivos = 1;
        [Tooltip("Vivos de mas por cada jugador adicional (0,5 = uno mas cada dos jugadores)")]
        public float extraPorJugador = 0f;
        [Tooltip("Cuantos aparecen en total en ese tercio por partida (0 = sin limite: repone al morir)")]
        public int totalPorPartida = 0;
        [Tooltip("Segundos desde que el equipo llega al tercio hasta que aparece el primero")]
        public float retrasoInicial = 20f;
        [Tooltip("Segundos entre una aparicion y la siguiente (tambien al reponer uno muerto)")]
        public float intervalo = 45f;
        [Tooltip("Vida al aparecer. 0 = la de su prefab (recomendado: estan equilibrados asi)")]
        public float vida = 0f;
        [Tooltip("Si esta marcado no se retira al cambiar de tercio: persigue al equipo (el Nemesis)")]
        public bool siguealEquipo = false;

        // Estado (solo servidor)
        [System.NonSerialized] public readonly List<EnemyBehaviour> vivos = new List<EnemyBehaviour>();
        [System.NonSerialized] public int aparecidos;
        [System.NonSerialized] public float proximo = -1f;
    }

    [Header("Tipos de enemigo especial")]
    public TipoEspecial[] tipos = new TipoEspecial[0];

    [Header("Colocacion")]
    [Tooltip("Distancia minima entre el punto de aparicion y CUALQUIER jugador")]
    public float distanciaMinima = 18f;
    [Tooltip("Distancia maxima entre el punto y el jugador al que va")]
    public float distanciaMaxima = 70f;
    [Tooltip("Cuantos puntos se comprueban a fondo (vista y ruta) por intento")]
    public int puntosPorIntento = 8;
    [Tooltip("Angulo del cono de vision del jugador: no aparecen dentro de el")]
    public float conoVision = 140f;
    public float alturaOjos = 1.8f;

    [Header("Retirada")]
    [Tooltip("Si el equipo ya no esta en su tercio, se retira a partir de esta distancia (si nadie lo ve)")]
    public float distanciaRetirada = 40f;

    [Header("Control")]
    public bool activo = true;
    [Tooltip("Escribe en la consola cada aparicion y retirada")]
    public bool registro = true;

    private NavMeshPath _ruta;
    private int _tercioAnterior = -1;
    private bool _servidor;
    private float _siguienteRevision;
    private readonly List<EnemySpawnPoint> _candidatos = new List<EnemySpawnPoint>();
    private static readonly float[] AlturasCuerpo = { 0.3f, 1.0f, 1.8f };

    void Awake()
    {
        _ruta = new NavMeshPath();
    }

    void Update()
    {
        if (!activo) return;
        var red = NetworkManager.Singleton;
        if (red == null || !red.IsServer) { _servidor = false; return; }
        if (!_servidor) { _servidor = true; Reiniciar(); }   // nada de la ultima partida que se llevo desde aqui
        if (!SalaEspera.EnJuego || ModoArcade.Preparando || NetworkPlayer.AllPlayers.Count == 0) return;
        if (MatchManager.Victoria) return;

        int tercio = TercioActual();
        if (tercio != _tercioAnterior)
        {
            // Llegada a un tercio nuevo: arrancan los relojes de sus especiales
            foreach (var t in tipos)
                if (t != null && t.tercio == tercio && t.proximo < 0f)
                    t.proximo = Time.time + t.retrasoInicial;
            _tercioAnterior = tercio;
        }

        if (_horda == null) _horda = FindFirstObjectByType<HordeDirector>();
        bool porRachas = _horda != null && _horda.active && _horda.PorRachas;
        if (porRachas) AtenderPedidos(tercio); else _pedidos = 0;
        AtenderChat(tercio);

        bool revisar = Time.time >= _siguienteRevision;
        if (revisar) _siguienteRevision = Time.time + 1f;

        foreach (var t in tipos)
        {
            if (t == null || t.prefab == null) continue;
            Limpiar(t);
            if (revisar) RetirarSiToca(t, tercio);

            if (porRachas) continue;
            if (t.tercio != tercio || t.proximo < 0f || Time.time < t.proximo) continue;
            if (t.vivos.Count >= Tope(t)) continue;
            if (t.totalPorPartida > 0 && t.aparecidos >= t.totalPorPartida) continue;

            // Si no hay sitio ahora, se reintenta pronto sin gastar el intervalo
            t.proximo = Aparecer(t) ? Time.time + t.intervalo : Time.time + 3f;
        }
    }

    // ---------- Con la horda (Historia) ----------

    private HordeDirector _horda;
    private int _pedidos;
    private float _pedidosHasta, _siguienteIntento;
    private TipoEspecial _ultimoTraido;
    private readonly List<TipoEspecial> _posibles = new List<TipoEspecial>();

    /// <summary>Que vengan 'cuantos' especiales del tercio actual con la horda que empieza.</summary>
    public void TraerConHorda(int cuantos)
    {
        _pedidos = cuantos;
        _pedidosHasta = Time.time + 25f;     // si no hay sitio, no se quedan para la siguiente
        _siguienteIntento = Time.time + 3f;  // un poco despues de los primeros comunes
    }

    private void AtenderPedidos(int tercio)
    {
        if (_pedidos <= 0 || Time.time < _siguienteIntento) return;
        if (Time.time > _pedidosHasta) { _pedidos = 0; return; }

        _posibles.Clear();
        foreach (var t in tipos)
        {
            if (t == null || t.prefab == null || t.tercio != tercio) continue;
            Limpiar(t);
            if (t.vivos.Count >= Tope(t)) continue;
            if (t.totalPorPartida > 0 && t.aparecidos >= t.totalPorPartida) continue;
            _posibles.Add(t);
        }
        if (_posibles.Count == 0) { _pedidos = 0; return; }

        // Que no salga siempre el mismo si hay otro
        if (_posibles.Count > 1) _posibles.Remove(_ultimoTraido);
        var elegido = _posibles[Random.Range(0, _posibles.Count)];
        if (Aparecer(elegido, true)) { _pedidos--; _ultimoTraido = elegido; _siguienteIntento = Time.time + 4f; }
        else _siguienteIntento = Time.time + 1f;
    }

    // ---------- Pedidos por el chat de Twitch (Historia y Arcade) ----------

    private readonly Queue<string> _delChat = new Queue<string>();
    private float _chatHasta, _chatSiguiente;
    private EnemyBehaviour _recienAparecido;

    /// <summary>Que venga un especial del tercio actual, con ese nombre encima (o sin el).</summary>
    public void TraerDelChat(string nombre)
    {
        if (_delChat.Count >= 3) return;
        _delChat.Enqueue(nombre ?? "");
        _chatHasta = Time.time + 25f;
    }

    private void AtenderChat(int tercio)
    {
        if (_delChat.Count == 0 || Time.time < _chatSiguiente) return;
        if (Time.time > _chatHasta) { _delChat.Clear(); return; }
        _chatSiguiente = Time.time + 1f;

        // Aunque ya hayan salido todos los de la partida, pero sin pasar del tope a la vez
        _posibles.Clear();
        foreach (var t in tipos)
        {
            if (t == null || t.prefab == null || t.tercio != tercio) continue;
            Limpiar(t);
            if (t.vivos.Count < Tope(t)) _posibles.Add(t);
        }
        if (_posibles.Count == 0 || !Aparecer(_posibles[Random.Range(0, _posibles.Count)], true)) return;
        _recienAparecido.PonerNombre(_delChat.Dequeue());
        ModoTwitch.Anotar(_recienAparecido);
    }

    /// <summary>Empezar de cero: los relojes y las cuentas de todos los tipos (nivel nuevo de Arcade).</summary>
    public void Reiniciar()
    {
        _tercioAnterior = -1;
        _pedidos = 0;
        _delChat.Clear();
        foreach (var t in tipos)
            if (t != null) { t.vivos.Clear(); t.aparecidos = 0; t.proximo = -1f; }
    }

    // El tercio mas avanzado al que ha llegado el equipo (nunca retrocede)
    private static int TercioActual()
    {
        return ProgresoTercios.Instance != null ? Mathf.Clamp(ProgresoTercios.Instance.TercioAlcanzado, 1, 3) : 1;
    }

    private static int Tope(TipoEspecial t)
    {
        int jugadores = 0;
        foreach (var p in NetworkPlayer.AllPlayers)
            if (p != null && p.GetComponent<NetworkPlayer>() != null) jugadores++;
        return t.maxVivos + Mathf.FloorToInt(t.extraPorJugador * Mathf.Max(0, jugadores - 1));
    }

    private static void Limpiar(TipoEspecial t)
    {
        for (int i = t.vivos.Count - 1; i >= 0; i--)
            if (t.vivos[i] == null || !t.vivos[i].IsSpawned || t.vivos[i].IsDead)
                t.vivos.RemoveAt(i);
    }

    // ---------- Aparecer ----------

    // dondeEsteElEquipo: sale en el tercio en el que esta el jugador, no en el suyo. Al
    // escapar de la bomba se vuelve al 1.er tercio y alli tambien tienen que llegar.
    private bool Aparecer(TipoEspecial t, bool dondeEsteElEquipo = false)
    {
        PlayerController objetivo = JugadorAlAzar();
        if (objetivo == null) return false;
        int tercio = dondeEsteElEquipo ? ZonaTercio.TercioEn(objetivo.transform.position) : t.tercio;
        if (tercio == 0) tercio = t.tercio;   // fuera de las zonas
        if (!BuscarPunto(tercio, objetivo.transform, out Vector3 pos)) return false;

        EnemyBehaviour enemigo = Instantiate(t.prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        enemigo.gameObject.SetActive(true);
        enemigo.prefabIndex = -1;   // no es de la horda: no lo restaura el cambio de anfitrion

        var netObj = enemigo.GetComponent<NetworkObject>();
        if (netObj == null)
        {
            Debug.LogError("[Especiales] " + t.prefab.name + " no tiene NetworkObject");
            Destroy(enemigo.gameObject);
            return false;
        }
        netObj.Spawn();

        // La vida despues de Spawn (antes no existe la variable de red)
        if (t.vida > 0f) enemigo.SetMaxHealth(t.vida);

        t.vivos.Add(enemigo);
        t.aparecidos++;
        _recienAparecido = enemigo;
        if (registro) Debug.Log("[Especiales] Aparece " + Nombre(t) + " en el tercio " + tercio + " (" + pos + ")");
        return true;
    }

    // Un EnemySpawnPoint del tercio, lejos de todos, que nadie vea y con ruta
    private bool BuscarPunto(int tercio, Transform cerca, out Vector3 resultado)
    {
        resultado = Vector3.zero;
        if (!NavMesh.SamplePosition(cerca.position, out NavMeshHit destino, 3f, NavMesh.AllAreas) &&
            !NavMesh.SamplePosition(cerca.position, out destino, 8f, NavMesh.AllAreas))
            return false;

        float minSqr = distanciaMinima * distanciaMinima, maxSqr = distanciaMaxima * distanciaMaxima;
        var jugadores = NetworkPlayer.AllPlayers;

        _candidatos.Clear();
        foreach (var punto in EnemySpawnPoint.All)
        {
            if (punto == null) continue;
            Vector3 p = punto.transform.position;
            if (ZonaTercio.TercioEn(p) != tercio) continue;
            if (Time.time - punto.ultimoUso < 4f) continue;
            if (PlanaSqr(p, cerca.position) > maxSqr) continue;

            bool cercaDeAlguien = false;
            foreach (var j in jugadores)
                if (j != null && PlanaSqr(p, j.transform.position) < minSqr) { cercaDeAlguien = true; break; }
            if (!cercaDeAlguien) _candidatos.Add(punto);
        }

        for (int i = _candidatos.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (_candidatos[i], _candidatos[k]) = (_candidatos[k], _candidatos[i]);
        }

        int comprobados = 0;
        foreach (var punto in _candidatos)
        {
            if (comprobados++ >= puntosPorIntento) break;
            Vector2 desvio = Random.insideUnitCircle * punto.radio;
            Vector3 c = punto.transform.position + new Vector3(desvio.x, 0f, desvio.y);
            if (!NavMesh.SamplePosition(c, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
            if (AlguienLoVe(hit.position)) continue;
            if (!NavMesh.CalculatePath(hit.position, destino.position, NavMesh.AllAreas, _ruta) ||
                _ruta.status != NavMeshPathStatus.PathComplete) continue;

            punto.ultimoUso = Time.time;
            resultado = hit.position;
            return true;
        }
        return false;
    }

    // ---------- Retirar ----------

    // El equipo ha dejado atras su tercio y no esta cerca: fuera, sin cadaver ni botin
    private void RetirarSiToca(TipoEspecial t, int tercioEquipo)
    {
        if (t.siguealEquipo || t.tercio == tercioEquipo) return;

        float limiteSqr = distanciaRetirada * distanciaRetirada;
        for (int i = t.vivos.Count - 1; i >= 0; i--)
        {
            var e = t.vivos[i];
            Vector3 pos = e.transform.position;

            bool cerca = false;
            foreach (var j in NetworkPlayer.AllPlayers)
                if (j != null && PlanaSqr(pos, j.transform.position) < limiteSqr) { cerca = true; break; }
            if (cerca || AlguienLoVe(pos)) continue;

            t.vivos.RemoveAt(i);
            e.NetworkObject.Despawn(true);
            if (registro) Debug.Log("[Especiales] Se retira " + Nombre(t) + ": el equipo ya no esta en el tercio " + t.tercio);
        }
    }

    // ---------- Comun ----------

    private static PlayerController JugadorAlAzar()
    {
        var jugadores = NetworkPlayer.AllPlayers;
        for (int i = 0; i < 5 && jugadores.Count > 0; i++)
        {
            var p = jugadores[Random.Range(0, jugadores.Count)];
            if (p != null) return p;
        }
        return null;
    }

    // Igual que la horda: cono hacia delante, la bruma tapa, y alguna parte del
    // cuerpo a la vista desde los ojos
    private bool AlguienLoVe(Vector3 pos)
    {
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null) continue;
            Vector3 hacia = pos - p.transform.position;
            hacia.y = 0f;
            if (hacia.sqrMagnitude < 0.01f) return true;
            if (Bruma.Tapa(pos, p.transform.position)) continue;
            if (Vector3.Angle(p.transform.forward, hacia.normalized) > conoVision * 0.5f) continue;

            Vector3 ojos = p.transform.position + Vector3.up * alturaOjos;
            foreach (float h in AlturasCuerpo)
                if (!Physics.Linecast(ojos, pos + Vector3.up * h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return true;
        }
        return false;
    }

    private static float PlanaSqr(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static string Nombre(TipoEspecial t) => string.IsNullOrEmpty(t.nombre) ? t.prefab.name : t.nombre;

    /// <summary>Cuantos especiales hay vivos (para depurar o un HUD).</summary>
    public int Vivos
    {
        get { int n = 0; foreach (var t in tipos) if (t != null) n += t.vivos.Count; return n; }
    }
}
