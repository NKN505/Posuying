using UnityEngine;

public enum FaseHorda : byte { Calma = 0, Aviso = 1, Horda = 2, Respiro = 3 }

// El ritmo de las hordas en el modo Historia, como el director de Left 4 Dead:
//
//   Calma   -> pocos enemigos o ninguno, sueltos por el mapa y sin saber donde estas
//   Aviso   -> unos segundos: se avisa y la musica sube, todavia no ha llegado nadie
//   Horda   -> un numero CERRADO de enemigos que va a por el equipo, con algun especial
//   Respiro -> no aparece nadie: tiempo para curarse, recargar y moverse
//
// La horda termina cuando ha salido entera y casi no queda nadie en pie, no por
// reloj: si el equipo la limpia rapido, descansa antes.
//
// Aqui solo se decide la fase y los numeros. Colocar enemigos es cosa de
// HordeDirector y DirectorEspeciales. Solo en el servidor; la fase viaja a los
// demas por MatchManager. El modo Arcade no lo usa: tiene su propio ritmo.
[System.Serializable]
public class RitmoHordas
{
    [Tooltip("Desmarcado = como antes: un goteo continuo de enemigos con picos")]
    public bool activo = true;

    [Header("Calma")]
    [Tooltip("Segundos de calma al empezar la partida, antes del primer aviso")]
    public float primeraCalma = 40f;
    [Tooltip("Segundos de calma entre hordas (al azar entre los dos)")]
    public Vector2 calma = new Vector2(45f, 80f);
    [Tooltip("Enemigos sueltos en calma (al azar entre los dos, los dos incluidos)")]
    public Vector2Int sueltos = new Vector2Int(0, 3);
    [Tooltip("Al llegar a un tercio nuevo quedan al menos estos segundos de calma")]
    public float calmaAlLlegar = 20f;
    [Tooltip("Si el equipo va muy mal, la horda espera hasta estos segundos de mas")]
    public float esperaSiVaisMal = 25f;
    [Tooltip("Calma entre hordas mientras se escapa de la bomba: ahi se aprieta")]
    public Vector2 calmaEscapando = new Vector2(10f, 18f);

    [Header("Aviso")]
    public float aviso = 5f;

    [Header("Horda")]
    [Tooltip("Enemigos de cada horda en el tercio 1, 2 y 3 (con un jugador en buen estado)")]
    public int[] tamano = { 12, 16, 20 };
    [Tooltip("Cada cuanto salen y cuantos de golpe")]
    public float intervalo = 0.4f;
    public int tanda = 3;
    [Tooltip("La horda acaba cuando ya ha salido entera y quedan estos o menos")]
    public int restantesParaAcabar = 2;
    [Tooltip("Segundos para que salga entera; lo que no haya cabido se pierde")]
    public float maximoSaliendo = 30f;
    [Tooltip("Segundos como mucho de horda, aunque queden enemigos")]
    public float maximoHorda = 90f;

    [Header("Especiales con la horda")]
    [Range(0f, 1f)] [Tooltip("Probabilidad de que venga uno")]
    public float probabilidadUno = 0.8f;
    [Range(0f, 1f)] [Tooltip("Probabilidad de que, viniendo uno, venga otro mas")]
    public float probabilidadDos = 0.35f;

    [Header("Respiro")]
    public float respiro = 15f;

    // ---------- Estado (solo servidor) ----------

    public FaseHorda Fase { get; private set; }
    /// <summary>Cuantos faltan por salir de la horda actual.</summary>
    public int Pendientes { get; private set; }
    /// <summary>Cuantos sueltos se quieren en esta calma.</summary>
    public int Sueltos { get; private set; }
    /// <summary>Cuantas hordas han empezado en esta partida.</summary>
    public int Hordas { get; private set; }

    private bool _empezado;
    private float _hasta, _faseDesde, _esperando;

    /// <summary>Partida nueva: se vuelve a la primera calma.</summary>
    public void Reiniciar()
    {
        _empezado = false;
        Pendientes = Hordas = 0;
        Fase = FaseHorda.Calma;
    }

    /// <summary>Un paso. Devuelve true el instante en que empieza una horda.</summary>
    public bool Avanzar(int tercio, float dificultad, int vivos, bool apurados, bool escapando)
    {
        float ahora = Time.time;
        if (!_empezado)
        {
            _empezado = true;
            Entrar(FaseHorda.Calma, primeraCalma);
            Sueltos = 0;   // al empezar, silencio
        }

        switch (Fase)
        {
            case FaseHorda.Calma:
                // La bomba acaba de colocarse: no se espera a que acabe una calma larga
                if (escapando) _hasta = Mathf.Min(_hasta, _faseDesde + calmaEscapando.y);
                if (ahora < _hasta) break;
                if (apurados && !escapando && _esperando < esperaSiVaisMal) { _esperando += Time.deltaTime; break; }
                Entrar(FaseHorda.Aviso, aviso);
                break;

            case FaseHorda.Aviso:
                if (ahora < _hasta) break;
                int i = Mathf.Clamp(tercio, 1, Mathf.Max(1, tamano.Length)) - 1;
                Pendientes = tamano.Length > 0 ? Mathf.Max(1, Mathf.RoundToInt(tamano[i] * dificultad)) : 0;
                Hordas++;
                Entrar(FaseHorda.Horda, maximoHorda);
                return true;

            case FaseHorda.Horda:
                if (ahora - _faseDesde > maximoSaliendo) Pendientes = 0;
                if ((Pendientes <= 0 && vivos <= restantesParaAcabar) || ahora >= _hasta)
                {
                    Pendientes = 0;
                    Entrar(FaseHorda.Respiro, escapando ? 0f : respiro);
                }
                break;

            case FaseHorda.Respiro:
                if (ahora < _hasta) break;
                Vector2 c = escapando ? calmaEscapando : calma;
                Entrar(FaseHorda.Calma, Random.Range(c.x, c.y));
                Sueltos = Random.Range(sueltos.x, sueltos.y + 1);
                break;
        }
        return false;
    }

    private void Entrar(FaseHorda fase, float segundos)
    {
        Fase = fase;
        _faseDesde = Time.time;
        _hasta = Time.time + segundos;
        _esperando = 0f;
    }

    /// <summary>El equipo ha llegado a un tercio nuevo: que pueda mirar alrededor.</summary>
    public void LlegadaATercio()
    {
        if (Fase == FaseHorda.Calma) _hasta = Mathf.Max(_hasta, Time.time + calmaAlLlegar);
    }

    /// <summary>Que venga ya la siguiente (lo pide el chat de Twitch). False si ya hay una en camino.</summary>
    public bool Adelantar()
    {
        if (!_empezado || Fase == FaseHorda.Aviso || Fase == FaseHorda.Horda) return false;
        Entrar(FaseHorda.Aviso, aviso);
        return true;
    }

    public void HaSalidoUno() => Pendientes = Mathf.Max(0, Pendientes - 1);

    /// <summary>Cuantos especiales vienen con esta horda: ninguno, uno o dos.</summary>
    public int TirarEspeciales()
    {
        if (Random.value >= probabilidadUno) return 0;
        return Random.value < probabilidadDos ? 2 : 1;
    }
}
