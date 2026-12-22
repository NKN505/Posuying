using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Minimapa de puntos, abajo a la izquierda.
//
// NO usa una segunda camara ni una RenderTexture: se toman las posiciones del
// mundo y se pintan como puntos en el Canvas. Asi no cuesta render (que ya nos
// dio un susto con la GPU al 100%), no hay que preparar capas ni assets, y
// sobre un mapa greybox se lee mucho mejor que una vista cenital real.
//
// Azul = jugadores, verde = NPCs, rojo = enemigos.
//
// Se pone en el Canvas; se construye solo (igual que TeamHUD).
public class Minimap : MonoBehaviour
{
    [Header("Referencias")]
    public Canvas canvas;

    [Header("Colocacion")]
    public Vector2 anchorPosition = new Vector2(20f, 20f);   // desde abajo a la izquierda
    public float diameter = 180f;

    private const float dotSize = 6f, playerDotSize = 9f;
    private static readonly Color playerColor = new Color(0.55f, 0.74f, 0.95f, 1f);
    private static readonly Color npcColor = EstiloHud.Verde;
    private static readonly Color enemyColor = EstiloHud.Rojo;

    [Header("Comportamiento")]
    [Tooltip("El mapa gira contigo: arriba es siempre hacia donde miras")]
    public bool rotateWithPlayer = true;

    private RectTransform _container;
    private RectTransform _dotsRoot;
    private readonly List<Image> _dots = new List<Image>();
    private RectTransform _yo, _norte;
    private bool _built;

    void Update()
    {
        if (!_built)
        {
            TryBuild();
            return;
        }

        var local = NetworkPlayer.LocalPlayer;
        // En la sala de espera no hay mapa que mirar
        bool visible = GameSettings.MinimapEnabled && local != null && SalaEspera.EnJuego && !UIState.NetMenuOpen &&
                       !ModoArcade.SinMapa && !(MatchManager.Instance != null && MatchManager.Instance.MatchOver);

        _container.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 center = local.transform.position;
        float heading = rotateWithPlayer ? HeadingOf(local) : 0f;

        float range = Mathf.Max(5f, GameSettings.MinimapRange);
        float pixelsPerMeter = (diameter * 0.5f) / range;

        int used = 0;

        // Tu flecha siempre en el centro (fija arriba si el mapa gira contigo)
        _yo.localRotation = Quaternion.Euler(0f, 0f, rotateWithPlayer ? 0f : -HeadingOf(local));
        // La N da vueltas por el borde
        float norte = heading * Mathf.Deg2Rad;
        _norte.anchoredPosition = new Vector2(-Mathf.Sin(norte), Mathf.Cos(norte)) * (diameter * 0.5f - 1f);

        var players = NetworkPlayer.AllPlayers;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null || p == local) continue;

            // Los companeros nunca desaparecen: si estan lejos se pegan al borde.
            // Perder de vista a una persona en el mapa es peor que un punto impreciso.
            if (TryProject(p.transform.position, center, heading, pixelsPerMeter,
                           true, playerDotSize, out Vector2 at))
                PlaceDot(ref used, at, playerDotSize, playerColor);
        }

        var npcs = NpcSurvivor.All;
        for (int i = 0; i < npcs.Count; i++)
        {
            var npc = npcs[i];
            if (npc == null) continue;

            // Los NPC cuentan como companeros: tampoco se pierden de vista
            if (TryProject(npc.transform.position, center, heading, pixelsPerMeter,
                           true, dotSize, out Vector2 at))
                PlaceDot(ref used, at, dotSize, npcColor);
        }

        var enemies = EnemyBehaviour.All;
        for (int i = 0; i < enemies.Count; i++)
        {
            var enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;   // los cadaveres no son amenaza

            // Los enemigos NO se clavan al borde: con una horda de 30 el minimapa
            // seria un anillo rojo permanente que no dice nada.
            if (TryProject(enemy.transform.position, center, heading, pixelsPerMeter,
                           false, dotSize, out Vector2 at))
                PlaceDot(ref used, at, dotSize, enemyColor);
        }

        for (int i = used; i < _dots.Count; i++)
            _dots[i].gameObject.SetActive(false);
    }

    // Hacia donde mira el jugador. Se usa la camara porque en primera persona
    // es la que manda: el cuerpo puede ir un paso por detras.
    private float HeadingOf(PlayerController local)
    {
        Camera cam = local.GetComponentInChildren<Camera>(true);
        Transform reference = cam != null ? cam.transform : local.transform;

        return reference.eulerAngles.y;
    }

    // Pasa una posicion del mundo a coordenadas del minimapa.
    // Devuelve false si esta fuera de alcance y no hay que pegarla al borde.
    private bool TryProject(Vector3 world, Vector3 center, float heading,
                            float pixelsPerMeter, bool clampToEdge, float size,
                            out Vector2 result)
    {
        Vector3 delta = world - center;
        Vector2 flat = new Vector2(delta.x, delta.z);   // el minimapa ignora la altura

        // OJO CON EL SIGNO. En este plano (X a la derecha, Z arriba) tu vector
        // "hacia delante" es (sin h, cos h). Al girarlo un angulo t queda en
        // (sin(h-t), cos(h-t)); para que "delante" caiga arriba, o sea en (0,1),
        // hace falta h-t = 0, es decir t = +h.
        //
        // Con -h no se corrige el giro: se DUPLICA, y queda (sin 2h, cos 2h).
        // Mirando al norte parece correcto y el mapa gira, asi que engana; pero
        // mirando al este todo sale espejado (izquierda y derecha cambiadas).
        if (heading != 0f)
            flat = Rotate(flat, heading);

        result = flat * pixelsPerMeter;

        // Se descuenta medio punto para que quede pegado por dentro del borde
        // y no se salga a medias del circulo.
        float radius = diameter * 0.5f - size * 0.5f;

        if (result.magnitude <= radius) return true;

        if (!clampToEdge)
        {
            result = Vector2.zero;
            return false;
        }

        result = result.normalized * radius;
        return true;
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);

        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private void PlaceDot(ref int used, Vector2 position, float size, Color color)
    {
        EnsureDots(used + 1);

        Image dot = _dots[used];
        dot.gameObject.SetActive(true);
        dot.color = color;

        RectTransform rt = dot.rectTransform;
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = position;

        used++;
    }

    // ---------- Construccion ----------

    private void TryBuild()
    {
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();

        if (canvas == null) return;

        var centro = new Vector2(0.5f, 0.5f);
        _container = EstiloHud.Nodo("Minimapa", canvas.transform, Vector2.zero, anchorPosition, new Vector2(diameter, diameter));
        _container.SetAsFirstSibling();   // nunca por encima de un menu
        EstiloHud.Caja("Fondo", _container, centro, Vector2.zero, new Vector2(diameter, diameter), EstiloHud.Fondo, EstiloHud.Circulo);
        EstiloHud.Caja("Vision", _container, centro, Vector2.zero, new Vector2(diameter, diameter), new Color(0.93f, 0.91f, 0.88f, 0.10f), EstiloHud.Cono)
                 .rectTransform.gameObject.SetActive(rotateWithPlayer);
        EstiloHud.Caja("AroMedio", _container, centro, Vector2.zero, new Vector2(diameter, diameter) * 0.5f, new Color(0.93f, 0.91f, 0.88f, 0.10f), EstiloHud.Aro);
        EstiloHud.Caja("Aro", _container, centro, Vector2.zero, new Vector2(diameter, diameter), new Color(0.93f, 0.91f, 0.88f, 0.45f), EstiloHud.Aro);

        // Los puntos cuelgan de aqui, centrados
        GameObject dotsGO = new GameObject("Puntos", typeof(RectTransform));
        _dotsRoot = dotsGO.GetComponent<RectTransform>();
        _dotsRoot.SetParent(_container, false);
        _dotsRoot.anchorMin = _dotsRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _dotsRoot.pivot = new Vector2(0.5f, 0.5f);
        _dotsRoot.sizeDelta = new Vector2(diameter, diameter);
        _dotsRoot.anchoredPosition = Vector2.zero;

        _yo = EstiloHud.Caja("Yo", _container, centro, Vector2.zero, new Vector2(15f, 15f), EstiloHud.Texto, EstiloHud.Punta).rectTransform;
        _norte = EstiloHud.Rotulo("Norte", _container, centro, Vector2.zero, new Vector2(20f, 20f), 14, TextAnchor.MiddleCenter, EstiloHud.Texto).rectTransform;
        _norte.GetComponent<Text>().text = "N";

        _built = true;
    }

    private void EnsureDots(int needed)
    {
        while (_dots.Count < needed)
        {
            GameObject go = new GameObject("Punto" + _dots.Count, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(_dotsRoot, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            Image image = go.GetComponent<Image>();
            image.sprite = EstiloHud.Circulo;
            image.raycastTarget = false;

            _dots.Add(image);
        }
    }
}
