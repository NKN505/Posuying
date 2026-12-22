using System.Collections.Generic;
using UnityEngine;

// El plano de un mapa Arcade: solo numeros, sin crear nada en la escena. Con la
// misma semilla y el mismo nivel sale identico en todas las maquinas, asi que por
// la red solo viaja la semilla.
//
// COMO ES (la idea de MegaBonk: losetas a alturas escalonadas unidas por rampas):
//   - Una cuadricula de parcelas separadas por calles.
//   - Cada CRUCE tiene una altura (multiplo de Escalon) y entre cruces vecinos hay
//     como mucho un escalon: las calles son las rampas y siempre se pueden andar.
//   - Cada PARCELA es llana, a la altura de alguna de sus esquinas. Por esa esquina
//     se entra andando; por los otros lados puede quedar un cortado.
//   - Por eso todo es accesible sin tener que comprobarlo.
public class PlanoArcade
{
    public const int N = 5;                 // parcelas por lado
    public const float Paso = 44f;          // de una calle a la siguiente
    public const float Calle = 8f;
    public const float Parcela = Paso - Calle;
    public const float Lado = N * Paso + Calle;
    public const float Escalon = 4f;
    private const float Talud = 2.5f;       // ancho del borde entre calle y parcela

    public class Solar
    {
        public int i, j;                    // parcela de la esquina
        public bool dobleX, dobleZ;
        public Rect zona;                   // en metros, (x, z)
        public float altura;
        public BloqueArcade bloque;
        public int giro;                    // cuartos de vuelta
        public Vector3 Centro => new Vector3(zona.center.x, altura, zona.center.y);
        public Vector3 AMapa(Vector3 local) => Centro + Quaternion.Euler(0f, giro * 90f, 0f) * local;
    }

    public readonly int semilla, nivel;
    public readonly List<Solar> solares = new List<Solar>();
    public Solar inicio, salida;
    public readonly List<Vector3> llaves = new List<Vector3>();

    /// <summary>Sitios para objetos, por orden: el servidor usa los primeros que toquen segun cuantos sean.</summary>
    public readonly List<Vector3> balas = new List<Vector3>(), cartuchos = new List<Vector3>(), botiquines = new List<Vector3>();
    /// <summary>El alijo vigilado (mas botin), o null si no ha cabido.</summary>
    public Vector3? alijo;
    public readonly bool[] asfaltoX = new bool[N + 1], asfaltoZ = new bool[N + 1];
    public readonly bool[,] perdidoX = new bool[N + 1, N], perdidoZ = new bool[N, N + 1];

    private readonly float[,] _cruce = new float[N + 1, N + 1];
    private readonly Solar[,] _de = new Solar[N, N];
    private readonly AzarArcade _azar;

    public PlanoArcade(int semilla, int nivel, BloqueArcade[] bloques, int cuantasLlaves)
    {
        this.semilla = semilla;
        this.nivel = Mathf.Clamp(nivel, 1, 3);
        _azar = new AzarArcade(semilla * 31 + nivel * 7919);

        Alturas();
        Solares();
        Especiales();
        RepartirBloques(bloques);
        AlturasDeSolar();
        Llaves(cuantasLlaves);

        float[] probAsfalto = { 0.8f, 0.25f, 0.5f };
        for (int k = 0; k <= N; k++)
        {
            asfaltoX[k] = _azar.Valor() < probAsfalto[this.nivel - 1];
            asfaltoZ[k] = _azar.Valor() < probAsfalto[this.nivel - 1];
        }
        for (int i = 0; i <= N; i++)
            for (int j = 0; j < N; j++)
            {
                perdidoX[i, j] = _azar.Valor() < 0.4f;
                perdidoZ[j, i] = _azar.Valor() < 0.4f;
            }
        Botin();
    }

    // ---------- Construccion ----------

    private void Alturas()
    {
        // Ruido suave: una rejilla gruesa de valores al azar, interpolada
        var gruesa = new float[6, 6];
        for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) gruesa[i, j] = _azar.Valor();

        var escalones = new int[N + 1, N + 1];
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= N; j++)
            {
                float u = i * 0.8f, v = j * 0.8f;
                int a = Mathf.Min(4, (int)u), b = Mathf.Min(4, (int)v);
                float r = Mathf.Lerp(Mathf.Lerp(gruesa[a, b], gruesa[a + 1, b], u - a),
                                     Mathf.Lerp(gruesa[a, b + 1], gruesa[a + 1, b + 1], u - a), v - b);
                escalones[i, j] = Mathf.Clamp(Mathf.FloorToInt((r - 0.5f) * 7f + 1.9f), 0, 3);
            }

        // Entre cruces vecinos, un escalon como mucho
        for (int vuelta = 0; vuelta < 4; vuelta++)
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                {
                    int tope = escalones[i, j];
                    if (i > 0) tope = Mathf.Min(tope, escalones[i - 1, j] + 1);
                    if (i < N) tope = Mathf.Min(tope, escalones[i + 1, j] + 1);
                    if (j > 0) tope = Mathf.Min(tope, escalones[i, j - 1] + 1);
                    if (j < N) tope = Mathf.Min(tope, escalones[i, j + 1] + 1);
                    escalones[i, j] = tope;
                }

        for (int i = 0; i <= N; i++) for (int j = 0; j <= N; j++) _cruce[i, j] = escalones[i, j] * Escalon;
    }

    private void Solares()
    {
        int dobles = _azar.Entero(3, 5);
        for (int intento = 0; intento < 60 && dobles > 0; intento++)
        {
            bool enX = _azar.Valor() < 0.5f;
            int i = _azar.Entero(0, enX ? N - 1 : N), j = _azar.Entero(0, enX ? N : N - 1);
            int i2 = enX ? i + 1 : i, j2 = enX ? j : j + 1;
            // Las esquinas del mapa se guardan para el inicio y la salida
            if (EsEsquina(i, j) || EsEsquina(i2, j2) || _de[i, j] != null || _de[i2, j2] != null) continue;
            var s = new Solar { i = i, j = j, dobleX = enX, dobleZ = !enX };
            _de[i, j] = _de[i2, j2] = s;
            dobles--;
        }

        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                if (_de[i, j] == null) _de[i, j] = new Solar { i = i, j = j };
                var s = _de[i, j];
                if (s.i != i || s.j != j) continue;
                s.zona = new Rect(i * Paso + Calle, j * Paso + Calle,
                                  s.dobleX ? Paso + Parcela : Parcela, s.dobleZ ? Paso + Parcela : Parcela);
                solares.Add(s);
            }
    }

    private static bool EsEsquina(int i, int j) => (i == 0 || i == N - 1) && (j == 0 || j == N - 1);

    private void Especiales()
    {
        // Se empieza en una esquina y se sale por la contraria
        bool a = _azar.Valor() < 0.5f, b = _azar.Valor() < 0.5f;
        inicio = _de[a ? 0 : N - 1, b ? 0 : N - 1];
        salida = _de[a ? N - 1 : 0, b ? N - 1 : 0];
    }

    private void RepartirBloques(BloqueArcade[] bloques)
    {
        var usados = new Dictionary<BloqueArcade, int>();
        // De dentro afuera no hace falta: se baraja para que no salgan siempre igual
        var orden = new List<Solar>(solares);
        for (int k = orden.Count - 1; k > 0; k--)
        {
            int m = _azar.Entero(0, k + 1);
            (orden[k], orden[m]) = (orden[m], orden[k]);
        }

        foreach (var s in orden)
        {
            bool doble = s.dobleX || s.dobleZ;
            var uso = s == inicio ? BloqueArcade.Uso.Inicio : s == salida ? BloqueArcade.Uso.Salida : BloqueArcade.Uso.Normal;

            float total = 0f;
            foreach (var b in bloques) total += Peso(b, uso, doble, usados);
            float r = _azar.Valor() * total;
            foreach (var b in bloques)
            {
                float p = Peso(b, uso, doble, usados);
                if (p <= 0f) continue;
                s.bloque = b;
                r -= p;
                if (r <= 0f) break;
            }
            if (s.bloque != null)
            {
                usados.TryGetValue(s.bloque, out int n);
                usados[s.bloque] = n + 1;
            }

            s.giro = doble ? (s.dobleX ? 0 : 1) + 2 * _azar.Entero(0, 2) : _azar.Entero(0, 4);
        }
    }

    // Cada vez que sale un bloque baja mucho su probabilidad: se repiten lo menos posible
    private float Peso(BloqueArcade b, BloqueArcade.Uso uso, bool doble, Dictionary<BloqueArcade, int> usados)
    {
        if (b == null || b.uso != uso || b.doble != doble) return 0f;
        float p = b.pesoPorNivel[nivel - 1];
        if (usados.TryGetValue(b, out int n)) p *= Mathf.Pow(0.0005f, n);
        return p;
    }

    private void AlturasDeSolar()
    {
        foreach (var s in solares)
        {
            int i2 = s.i + (s.dobleX ? 2 : 1), j2 = s.j + (s.dobleZ ? 2 : 1);
            // La altura que mas se repite en sus cruces; si empatan, al azar
            var veces = new SortedDictionary<int, float>();
            for (int i = s.i; i <= i2; i++)
                for (int j = s.j; j <= j2; j++)
                {
                    int h = Mathf.RoundToInt(_cruce[i, j] / Escalon);
                    veces.TryGetValue(h, out float v);
                    veces[h] = v + 1f + _azar.Valor() * 0.4f;
                }
            float mejor = 0f;
            foreach (var par in veces)
                if (par.Value > mejor) { mejor = par.Value; s.altura = par.Key * Escalon; }
        }
    }

    private void Llaves(int cuantas)
    {
        var elegidos = new List<Solar> { inicio, salida };
        for (int k = 0; k < cuantas; k++)
        {
            Solar mejor = null;
            float nota = -1f;
            foreach (var s in solares)
            {
                if (elegidos.Contains(s) || s.bloque == null || s.bloque.libres.Length == 0) continue;
                float cerca = float.MaxValue;
                foreach (var e in elegidos) cerca = Mathf.Min(cerca, Vector2.Distance(s.zona.center, e.zona.center));
                cerca *= 0.75f + 0.5f * _azar.Valor();   // repartidas, pero no siempre en el mismo sitio
                if (cerca > nota) { nota = cerca; mejor = s; }
            }
            if (mejor == null) break;
            elegidos.Add(mejor);
            llaves.Add(mejor.AMapa(mejor.bloque.libres[_azar.Entero(0, mejor.bloque.libres.Length)]));
        }
    }

    // Explorar compensa: los objetos salen junto a los edificios, repartidos y mejor
    // cuanto mas lejos del camino recto entre el inicio y la salida.
    private void Botin()
    {
        var hay = new Dictionary<Solar, int>();
        var puestos = new List<Vector3>(llaves);

        Solar mejor = null;
        float nota = -1f;
        foreach (var s in solares)
        {
            if (!TieneSitio(s)) continue;
            bool conLlave = false;
            foreach (var l in llaves) conLlave |= s.zona.Contains(new Vector2(l.x, l.z));
            if (conLlave) continue;
            float n = Desvio(s) * (0.6f + 0.8f * _azar.Valor());
            if (n > nota) { nota = n; mejor = s; }
        }
        if (mejor != null)
        {
            alijo = Rincon(mejor, puestos);
            if (alijo != null) { puestos.Add(alijo.Value); hay[mejor] = 2; }
        }

        Repartir(botiquines, 4, puestos, hay);
        Repartir(cartuchos, 6, puestos, hay);
        Repartir(balas, 12, puestos, hay);
    }

    private bool TieneSitio(Solar s) => s != inicio && s != salida && s.bloque != null && s.bloque.libres.Length > 0;

    // De 0 (en la recta del inicio a la salida) a 1 (en una esquina de las otras)
    private float Desvio(Solar s)
    {
        Vector2 a = inicio.zona.center, d = (salida.zona.center - a).normalized, v = s.zona.center - a;
        return Mathf.Clamp01(Mathf.Abs(v.x * d.y - v.y * d.x) / (Lado * 0.6f));
    }

    private void Repartir(List<Vector3> lista, int cuantos, List<Vector3> puestos, Dictionary<Solar, int> hay)
    {
        for (int k = 0; k < cuantos; k++)
        {
            Solar mejor = null;
            float nota = -1f;
            foreach (var s in solares)
            {
                if (!TieneSitio(s)) continue;
                float cerca = Lado;
                foreach (var p in lista) cerca = Mathf.Min(cerca, Vector2.Distance(s.zona.center, new Vector2(p.x, p.z)));
                hay.TryGetValue(s, out int ya);
                float n = (cerca + 20f) * (0.5f + 0.5f * Desvio(s)) * (0.6f + 0.8f * _azar.Valor()) / (1f + ya);
                if (n > nota) { nota = n; mejor = s; }
            }
            if (mejor == null) return;
            var sitio = Rincon(mejor, puestos);
            hay.TryGetValue(mejor, out int antes);
            hay[mejor] = antes + 1;
            if (sitio == null) continue;
            lista.Add(sitio.Value);
            puestos.Add(sitio.Value);
        }
    }

    // De los sitios despejados de la parcela, uno de los que estan mas pegados a lo construido
    private Vector3? Rincon(Solar s, List<Vector3> puestos)
    {
        var l = new List<KeyValuePair<float, Vector3>>();
        foreach (var libre in s.bloque.libres)
        {
            Vector3 p = s.AMapa(libre);
            bool pegado = false;
            foreach (var o in puestos) pegado |= (o - p).sqrMagnitude < 9f;
            if (pegado) continue;
            float d = 99f;
            foreach (var c in s.bloque.obstaculos)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(libre.x - c.centro.x) - c.tamano.x * 0.5f);
                float dz = Mathf.Max(0f, Mathf.Abs(libre.z - c.centro.z) - c.tamano.z * 0.5f);
                d = Mathf.Min(d, dx * dx + dz * dz);
            }
            l.Add(new KeyValuePair<float, Vector3>(d, p));
        }
        if (l.Count == 0) return null;
        l.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.x != b.Value.x ? a.Value.x.CompareTo(b.Value.x) : a.Value.z.CompareTo(b.Value.z));
        return l[_azar.Entero(0, Mathf.Min(4, l.Count))].Value;
    }

    // ---------- Consultas ----------

    /// <summary>El solar que contiene ese punto, o null si es calle o fuera del mapa.</summary>
    public Solar SolarEn(float x, float z)
    {
        int i = Mathf.FloorToInt((x - Calle * 0.5f) / Paso), j = Mathf.FloorToInt((z - Calle * 0.5f) / Paso);
        for (int a = i - 1; a <= i + 1; a++)
            for (int b = j - 1; b <= j + 1; b++)
            {
                if (a < 0 || b < 0 || a >= N || b >= N) continue;
                if (_de[a, b].zona.Contains(new Vector2(x, z))) return _de[a, b];
            }
        return null;
    }

    private float AlturaCalle(float x, float z)
    {
        x = Mathf.Clamp(x, 0f, Lado);
        z = Mathf.Clamp(z, 0f, Lado);
        Tramo(x, out int i, out float u);
        Tramo(z, out int j, out float v);
        int i2 = Mathf.Min(N, i + 1), j2 = Mathf.Min(N, j + 1);
        return Mathf.Lerp(Mathf.Lerp(_cruce[i, j], _cruce[i2, j], u), Mathf.Lerp(_cruce[i, j2], _cruce[i2, j2], u), v);
    }

    // Llano en el cruce y rampa suave hasta el siguiente
    private static void Tramo(float x, out int i, out float t)
    {
        i = Mathf.Clamp(Mathf.FloorToInt(x / Paso), 0, N);
        t = Mathf.Clamp01((x - i * Paso - Calle) / Parcela);
        t = t * t * (3f - 2f * t);
    }

    /// <summary>Altura del suelo en metros. Vale tambien para fuera del mapa (los montes de alrededor).</summary>
    public float Altura(float x, float z)
    {
        float fx = Mathf.Max(-x, x - Lado, 0f), fz = Mathf.Max(-z, z - Lado, 0f);
        float fuera = Mathf.Sqrt(fx * fx + fz * fz);
        if (fuera > 0f)
        {
            float t = Mathf.Clamp01(fuera / 9f);
            float lomas = Ondas(x, z);
            return AlturaCalle(x, z) + t * t * (3f - 2f * t) * (7f + 3f * lomas) + fuera * (0.1f + 0.08f * lomas);
        }

        var s = SolarEn(x, z);
        if (s == null) return AlturaCalle(x, z);

        // Borde de la parcela: de la altura de la calle a la suya
        float izq = x - s.zona.xMin, der = s.zona.xMax - x, aba = z - s.zona.yMin, arr = s.zona.yMax - z;
        float d = Mathf.Min(Mathf.Min(izq, der), Mathf.Min(aba, arr));
        if (d >= Talud) return s.altura;
        float bx = x, bz = z;
        if (d == izq) bx = s.zona.xMin; else if (d == der) bx = s.zona.xMax;
        else if (d == aba) bz = s.zona.yMin; else bz = s.zona.yMax;
        return Mathf.Lerp(AlturaCalle(bx, bz), s.altura, d / Talud);
    }

    /// <summary>Que suelo hay: R asfalto, G tierra, B hierba.</summary>
    public Color SueloEn(float x, float z)
    {
        float fx = Mathf.Max(-x, x - Lado, 0f), fz = Mathf.Max(-z, z - Lado, 0f);
        if (fx + fz > 0f) return new Color(0f, 0.25f, 0.9f, 1f);

        float onda = Ondas(x * 3f, z * 3f);
        var s = SolarEn(x, z);
        if (s != null)
        {
            float d = Mathf.Min(Mathf.Min(x - s.zona.xMin, s.zona.xMax - x), Mathf.Min(z - s.zona.yMin, s.zona.yMax - z));
            var tipo = s.bloque != null ? s.bloque.suelo : BloqueArcade.Suelo.Hierba;
            if (tipo == BloqueArcade.Suelo.Hierba) return new Color(0f, 0.15f + 0.35f * onda, 0.9f, 1f);
            float dentro = Mathf.Clamp01((d - 2f - 2.5f * onda) / 1.5f);
            Color centro = tipo == BloqueArcade.Suelo.Asfalto ? new Color(1f, 0.25f, 0f, 1f) : new Color(0f, 1f, 0.35f * onda, 1f);
            return Color.Lerp(new Color(0f, 0.35f, 0.9f, 1f), centro, dentro);
        }

        // Calle: distancia al eje de la que toque (en un cruce, la mas cercana manda)
        int i = Mathf.Clamp(Mathf.FloorToInt(x / Paso), 0, N), j = Mathf.Clamp(Mathf.FloorToInt(z / Paso), 0, N);
        // El camino serpentea un poco dentro de la calle
        float cx = Mathf.Abs(x - i * Paso - Calle * 0.5f + Mathf.Sin(z * 0.11f + i * 2f) * 0.9f);
        float cz = Mathf.Abs(z - j * Paso - Calle * 0.5f + Mathf.Sin(x * 0.11f + j * 2f) * 0.9f);
        // Los caminos de tierra se pierden entre la hierba en algunos tramos
        float vx = asfaltoX[i] ? 1f : Firme(z, perdidoX[i, Mathf.Min(j, N - 1)]);
        float vz = asfaltoZ[j] ? 1f : Firme(x, perdidoZ[Mathf.Min(i, N - 1), j]);
        float asfalto = 0f, tierra = 0f;
        Carril(cx, asfaltoX[i], onda, vx, ref asfalto, ref tierra);
        Carril(cz, asfaltoZ[j], onda, vz, ref asfalto, ref tierra);
        return new Color(asfalto, Mathf.Max(tierra, 0.25f), Mathf.Clamp01(1f - asfalto - tierra), 1f);
    }

    // 1 cerca de los cruces y 0 en mitad de un tramo perdido
    private static float Firme(float a, bool perdido)
    {
        if (!perdido) return 1f;
        float t = a - Mathf.Floor(a / Paso) * Paso - Calle;     // metros dentro del tramo
        return t <= 0f ? 1f : 1f - Mathf.Clamp01((Mathf.Min(t, Parcela - t) - 3f) / 5f);
    }

    private static void Carril(float d, bool deAsfalto, float onda, float firme, ref float asfalto, ref float tierra)
    {
        if (deAsfalto)
        {
            asfalto = Mathf.Max(asfalto, Mathf.Clamp01((3.6f - d) / 0.8f));
            tierra = Mathf.Max(tierra, Mathf.Clamp01((4.6f - d) / 1.2f) * 0.7f);
        }
        else tierra = Mathf.Max(tierra, Mathf.Clamp01((2.4f + onda * 1.4f - d) / 1.2f) * firme);
    }

    // Ondulacion barata entre 0 y 1 (sin PerlinNoise: aqui solo importa que sea igual en todas partes)
    private static float Ondas(float x, float z)
    {
        return 0.5f + 0.25f * Mathf.Sin(x * 0.071f + Mathf.Sin(z * 0.043f) * 1.7f)
                    + 0.25f * Mathf.Sin(z * 0.083f + Mathf.Sin(x * 0.037f) * 2.1f);
    }
}

// Azar propio: el de Unity lo usan tambien otros sistemas y cambiaria el resultado
// de una maquina a otra.
public class AzarArcade
{
    private uint _s;
    public AzarArcade(int semilla)
    {
        unchecked { _s = (uint)semilla * 2654435761u ^ 0x9E3779B9u; }
        if (_s == 0) _s = 1;
        for (int i = 0; i < 8; i++) Siguiente();
    }
    private uint Siguiente()
    {
        _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
        return _s;
    }
    /// <summary>De 0 a 1 (sin llegar a 1).</summary>
    public float Valor() => (Siguiente() >> 8) / 16777216f;
    /// <summary>De min (incluido) a max (sin incluir).</summary>
    public int Entero(int min, int max) => max <= min ? min : min + (int)(Siguiente() % (uint)(max - min));
    public float Entre(float a, float b) => a + (b - a) * Valor();
}
