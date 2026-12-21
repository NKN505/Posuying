using System.Collections.Generic;
using UnityEngine;

// Zonas del cuerpo para el dano por localizacion.
public enum ZonaCuerpo { Torso, Cabeza, Corazon, Extremidad, ManoPie }

// Por que parte del cuerpo de un enemigo ha pasado un disparo.
//
// Con el enemigo vivo la fisica solo ve su capsula de movimiento
// (CharacterController): RagdollDeath apaga los colliders de los huesos hasta
// que muere. Aqui se cruza el rayo con esos colliders "a mano", con la pose de
// este fotograma y sin encenderlos (el ragdoll no se toca).
// Donde no hay collider se pone una esfera en el hueso: la cabeza (si falta),
// las manos y los pies. El corazon es una esfera dentro del pecho, un poco a la
// izquierda.
//
// Se calcula en la maquina de quien dispara (lo que el ve es lo que cuenta),
// igual que el resto del dano del arma. Se anade solo al enemigo la primera vez
// que recibe un tiro: no hay que ponerlo en los prefabs.
public class ZonasCuerpo : MonoBehaviour
{
    // ---- Cuanto duele cada zona (multiplica el dano del arma) ----
    public static float Multiplicador(ZonaCuerpo zona)
    {
        switch (zona)
        {
            case ZonaCuerpo.Cabeza:     return 2.5f;
            case ZonaCuerpo.Corazon:    return 1.75f;
            case ZonaCuerpo.Extremidad: return 0.6f;    // brazos y piernas
            case ZonaCuerpo.ManoPie:    return 0.35f;
            default:                    return 1f;      // torso: el dano normal del arma
        }
    }

    /// <summary>Zona por la que entra el disparo y punto del cuerpo donde da.</summary>
    public static ZonaCuerpo Clasificar(EnemyBehaviour enemigo, RaycastHit hit, Vector3 direccion, out Vector3 punto)
    {
        punto = hit.point;
        if (enemigo == null) return ZonaCuerpo.Torso;
        var cuerpo = enemigo.GetComponent<ZonasCuerpo>();
        if (cuerpo == null) cuerpo = enemigo.gameObject.AddComponent<ZonasCuerpo>();
        return cuerpo.ClasificarRayo(hit, direccion, out punto);
    }

    /// <summary>Prepara las zonas ya, con la capsula como este ahora.</summary>
    public static void Asegurar(EnemyBehaviour enemigo)
    {
        var cuerpo = enemigo.GetComponent<ZonasCuerpo>();
        if (cuerpo == null) cuerpo = enemigo.gameObject.AddComponent<ZonasCuerpo>();
        if (!cuerpo._preparado) cuerpo.Preparar();
    }

    private class Pieza
    {
        public ZonaCuerpo zona;
        public Transform hueso;
        public Collider collider;      // null en las esferas puestas a mano
        public Vector3 centroLocal;    // esferas a mano: centro en el espacio del hueso
        public float radio;            // esferas a mano: radio en metros
    }

    private readonly List<Pieza> _piezas = new List<Pieza>();
    private Pieza _corazon;
    private float[] _t;
    private bool _preparado;
    private float _escala = 1f;        // altura del enemigo / 1,8 m
    private float _grosor = 1.3f;      // lo que puede recorrer la bala dentro de la capsula

    private ZonaCuerpo ClasificarRayo(RaycastHit hit, Vector3 dir, out Vector3 punto)
    {
        punto = hit.point;
        if (!_preparado) Preparar();
        if (dir.sqrMagnitude < 1e-6f) return ZonaCuerpo.Torso;
        dir.Normalize();

        // Muerto (ragdoll): los colliders ya estan encendidos y el rayo da en ellos
        for (int i = 0; i < _piezas.Count; i++)
            if (_piezas[i].collider != null && _piezas[i].collider == hit.collider) return _piezas[i].zona;

        Vector3 origen = hit.point - dir * hit.distance;
        float tMin = Mathf.Max(0f, hit.distance - 1f);
        float tMax = hit.distance + _grosor;
        float margen = 0.06f * _escala;

        // La primera pieza que atraviesa el rayo. Si otra entra casi a la vez
        // (se solapan: mano y antebrazo, cabeza y pecho) gana la mas concreta.
        // Manos y pies con el doble de margen: el final de la capsula del
        // antebrazo o de la espinilla les tapa medio volumen.
        if (_t == null || _t.Length != _piezas.Count) _t = new float[_piezas.Count];
        float tPrimera = float.MaxValue;
        for (int i = 0; i < _piezas.Count; i++)
        {
            _t[i] = float.MaxValue;
            float t;
            if (Cruza(_piezas[i], origen, dir, tMin, tMax, out t))
            {
                _t[i] = t;
                if (t < tPrimera) tPrimera = t;
            }
        }

        Pieza elegida = null;
        float tElegida = 0f;
        if (tPrimera < float.MaxValue)
            for (int i = 0; i < _piezas.Count; i++)
            {
                if (_t[i] > tPrimera + (_piezas[i].zona == ZonaCuerpo.ManoPie ? margen * 2f : margen)) continue;
                if (elegida == null || Concrecion(_piezas[i].zona) > Concrecion(elegida.zona))
                {
                    elegida = _piezas[i];
                    tElegida = _t[i];
                }
            }

        // Si no toca ninguna pieza (ha dado en la capsula, rozando), cuenta como torso
        ZonaCuerpo zona = ZonaCuerpo.Torso;
        if (elegida != null) { zona = elegida.zona; punto = origen + dir * tElegida; }

        // El corazon esta dentro del pecho: cuenta si la bala entra por el torso
        // (o por la capsula sin tocar otra pieza) y pasa por el
        float tc;
        if (zona == ZonaCuerpo.Torso && _corazon != null && Cruza(_corazon, origen, dir, tMin, tMax, out tc))
        {
            zona = ZonaCuerpo.Corazon;
            if (elegida == null) punto = origen + dir * tc;
        }
        return zona;
    }

    private static int Concrecion(ZonaCuerpo z)
    {
        switch (z)
        {
            case ZonaCuerpo.ManoPie:    return 3;
            case ZonaCuerpo.Cabeza:     return 2;
            case ZonaCuerpo.Extremidad: return 1;
            default:                    return 0;
        }
    }

    // ---------- Montar las piezas (una vez por enemigo) ----------

    private void Preparar()
    {
        _preparado = true;

        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            Vector3 s = transform.lossyScale;
            float alto = cc.height * Mathf.Abs(s.y);
            float radio = cc.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            _escala = Mathf.Max(0.3f, alto / 1.8f);
            _grosor = radio * 2f + 0.3f;
        }

        // 1) Los colliders de los huesos (los del ragdoll), por el nombre del hueso
        bool hayCabeza = false;
        var conCollider = new HashSet<Transform>();
        foreach (var c in GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger || c.gameObject == gameObject) continue;
            if (!(c is SphereCollider || c is CapsuleCollider || c is BoxCollider)) continue;
            ZonaCuerpo z = ZonaPorNombre(c.name);
            _piezas.Add(new Pieza { zona = z, hueso = c.transform, collider = c });
            conCollider.Add(c.transform);
            if (z == ZonaCuerpo.Cabeza) hayCabeza = true;
        }

        // 2) Los huesos que mueven la malla: cabeza, manos y pies sin collider
        var huesos = new HashSet<Transform>();
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var b in smr.bones)
                if (b != null) huesos.Add(b);

        Transform cabeza = null;
        foreach (var b in huesos)
        {
            string n = b.name.ToLowerInvariant();
            string padre = b.parent != null ? b.parent.name.ToLowerInvariant() : "";
            if (EsIK(n) || n.Contains("_end")) continue;

            if (n.Contains("head") && padre.Contains("neck"))
            {
                if (cabeza == null) cabeza = b;
            }
            // Manos y pies: por el hueso del que cuelgan (brazo, pierna) o por sus
            // dedos (hay esqueletos con las manos y los pies colgando de la raiz)
            else if ((n.Contains("hand") || n.Contains("palm")) && !n.Contains("finger") &&
                     (padre.Contains("arm") || TieneHijo(b, "fing", "index", "thumb", "digit")))
            {
                if (!conCollider.Contains(b)) AnadirMano(b);
            }
            else if (n.Contains("foot") && !n.Contains("finger") &&
                     (padre.Contains("leg") || padre.Contains("calf") || padre.Contains("shin") ||
                      TieneHijo(b, "toe", "ball", "fing", "digit")))
            {
                if (!conCollider.Contains(b)) AnadirPie(b);
            }
        }

        if (cabeza == null) return;
        Transform cuello = cabeza.parent;

        if (!hayCabeza)
        {
            // Sigue la linea del cuello hacia arriba: ahi esta el craneo
            Vector3 subida = cabeza.position - cuello.position;
            float largo = subida.magnitude;
            float r = Mathf.Clamp(largo * 1.15f, 0.1f * _escala, 0.3f);
            Vector3 dirCabeza = largo > 1e-4f ? subida / largo : transform.up;
            float avance = 0.7f;

            // Cuello vertical con mucho hueco hasta lo alto de la capsula (bichos
            // que son casi todo cabeza): la esfera crece hasta cubrir el craneo
            if (cc != null && Vector3.Dot(dirCabeza, transform.up) > 0.7f)
            {
                Vector3 tope = transform.TransformPoint(cc.center + Vector3.up * cc.height * 0.5f);
                float hueco = Vector3.Dot(tope - cabeza.position, transform.up);
                if (hueco * 0.5f > r) { r = Mathf.Min(hueco * 0.5f, 0.3f); avance = 0.9f; }
            }
            AnadirEsfera(ZonaCuerpo.Cabeza, cabeza, cabeza.position + dirCabeza * r * avance, r);
        }

        // Corazon: en el pecho (el hueso del que sale el cuello), un poco mas
        // abajo, a la izquierda del enemigo y hacia delante. Pequeno y fuera del
        // centro: un tiro al medio del pecho es torso; hay que apuntar al corazon.
        Transform baseCuello = cuello;
        while (baseCuello.parent != null && baseCuello.parent.name.ToLowerInvariant().Contains("neck"))
            baseCuello = baseCuello.parent;
        Transform pecho = baseCuello.parent;
        if (pecho != null)
        {
            Vector3 centro = pecho.position + (pecho.position - baseCuello.position) * 0.3f
                           - transform.right * 0.08f * _escala + transform.forward * 0.03f * _escala;
            _corazon = new Pieza
            {
                zona = ZonaCuerpo.Corazon, hueso = pecho,
                centroLocal = pecho.InverseTransformPoint(centro), radio = 0.07f * _escala
            };
        }
    }

    private void AnadirMano(Transform mano)
    {
        float r = 0.075f * _escala;
        Vector3 centro;
        Vector3 dedos = Vector3.zero;
        for (int i = 0; i < mano.childCount; i++) dedos += mano.GetChild(i).position;
        float largo = 0f;
        if (mano.childCount > 0)
        {
            dedos /= mano.childCount;
            largo = Vector3.Distance(mano.position, dedos);
        }
        if (largo > 0.02f)
        {
            // Entre la muneca y el nacimiento de los dedos, cubriendo los dedos
            r = Mathf.Clamp(largo, 0.05f * _escala, 0.12f * _escala);
            centro = Vector3.Lerp(mano.position, dedos, 0.6f);
        }
        else
        {
            Vector3 dir = mano.parent != null ? (mano.position - mano.parent.position).normalized : Vector3.zero;
            centro = mano.position + dir * r * 0.8f;
        }
        AnadirEsfera(ZonaCuerpo.ManoPie, mano, centro, r);
    }

    private void AnadirPie(Transform pie)
    {
        float r = 0.075f * _escala;
        Vector3 centro = pie.position + transform.forward * 0.05f * _escala;
        if (pie.childCount > 0)
        {
            Vector3 dedo = pie.GetChild(0).position;
            float largo = Vector3.Distance(pie.position, dedo);
            if (largo > 0.02f)
            {
                centro = Vector3.Lerp(pie.position, dedo, 0.5f);
                r = Mathf.Clamp(largo * 0.6f, 0.05f * _escala, 0.12f * _escala);
            }
        }
        AnadirEsfera(ZonaCuerpo.ManoPie, pie, centro, r);
    }

    private void AnadirEsfera(ZonaCuerpo zona, Transform hueso, Vector3 centroMundo, float radio)
    {
        _piezas.Add(new Pieza
        {
            zona = zona, hueso = hueso,
            centroLocal = hueso.InverseTransformPoint(centroMundo), radio = radio
        });
    }

    private static ZonaCuerpo ZonaPorNombre(string nombre)
    {
        string n = nombre.ToLowerInvariant();
        if (EsIK(n)) return ZonaCuerpo.Extremidad;     // huesos de IK con collider: patas enteras
        if (n.Contains("head") || n.Contains("skull")) return ZonaCuerpo.Cabeza;
        if (n.Contains("hand") || n.Contains("palm") || n.Contains("foot") || n.Contains("toe")) return ZonaCuerpo.ManoPie;
        if (n.Contains("arm") || n.Contains("leg") || n.Contains("thigh") || n.Contains("calf") ||
            n.Contains("shin") || n.Contains("knee") || n.Contains("elbow")) return ZonaCuerpo.Extremidad;
        return ZonaCuerpo.Torso;                        // cadera, columna, pecho, raiz
    }

    private static bool EsIK(string n)
    {
        return n.StartsWith("ik") || n.Contains("_ik") || n.Contains(" ik");
    }

    private static bool TieneHijo(Transform t, params string[] claves)
    {
        for (int i = 0; i < t.childCount; i++)
        {
            string h = t.GetChild(i).name.ToLowerInvariant();
            for (int k = 0; k < claves.Length; k++)
                if (h.Contains(claves[k])) return true;
        }
        return false;
    }

    // ---------- Cruces del rayo con cada forma ----------

    private static bool Cruza(Pieza p, Vector3 o, Vector3 d, float tMin, float tMax, out float t)
    {
        t = 0f;
        if (p.hueso == null) return false;
        if (p.collider == null)
            return CruzaEsfera(p.hueso.TransformPoint(p.centroLocal), p.radio, o, d, tMin, tMax, out t);

        Transform tr = p.collider.transform;
        Vector3 s = tr.lossyScale;
        s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));

        var esfera = p.collider as SphereCollider;
        if (esfera != null)
            return CruzaEsfera(tr.TransformPoint(esfera.center), esfera.radius * Mathf.Max(s.x, Mathf.Max(s.y, s.z)),
                               o, d, tMin, tMax, out t);

        var capsula = p.collider as CapsuleCollider;
        if (capsula != null)
        {
            int eje = capsula.direction;
            Vector3 ejeLocal = eje == 0 ? Vector3.right : eje == 1 ? Vector3.up : Vector3.forward;
            float escalaEje = eje == 0 ? s.x : eje == 1 ? s.y : s.z;
            float escalaRadio = eje == 0 ? Mathf.Max(s.y, s.z) : eje == 1 ? Mathf.Max(s.x, s.z) : Mathf.Max(s.x, s.y);
            float r = capsula.radius * escalaRadio;
            float medio = Mathf.Max(capsula.height * escalaEje * 0.5f - r, 0f);
            Vector3 c = tr.TransformPoint(capsula.center);
            Vector3 a = tr.TransformDirection(ejeLocal) * medio;
            return CruzaCapsula(c - a, c + a, r, o, d, tMin, tMax, out t);
        }

        var caja = p.collider as BoxCollider;
        if (caja != null) return CruzaCaja(tr, caja.center, caja.size, o, d, tMin, tMax, out t);

        return false;
    }

    private static bool CruzaEsfera(Vector3 c, float r, Vector3 o, Vector3 d, float tMin, float tMax, out float t)
    {
        t = 0f;
        Vector3 oc = o - c;
        float b = Vector3.Dot(oc, d);
        float disc = b * b - (oc.sqrMagnitude - r * r);
        if (disc < 0f) return false;
        float raiz = Mathf.Sqrt(disc);
        float t0 = -b - raiz, t1 = -b + raiz;
        if (t1 < tMin || t0 > tMax) return false;
        t = Mathf.Max(t0, tMin);
        return true;
    }

    // Punto mas cercano entre el tramo del rayo y el eje de la capsula
    // (Ericson, Real-Time Collision Detection 5.1.9)
    private static bool CruzaCapsula(Vector3 p0, Vector3 p1, float r, Vector3 o, Vector3 d,
                                     float tMin, float tMax, out float t)
    {
        t = 0f;
        Vector3 a0 = o + d * tMin;
        Vector3 d1 = d * (tMax - tMin);       // tramo del rayo
        Vector3 d2 = p1 - p0;                 // eje de la capsula
        Vector3 w = a0 - p0;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, w);
        float s1, s2;
        if (a <= 1e-8f) return false;
        float c = Vector3.Dot(d1, w);
        if (e <= 1e-8f)
        {
            s2 = 0f;
            s1 = Mathf.Clamp01(-c / a);
        }
        else
        {
            float b = Vector3.Dot(d1, d2);
            float den = a * e - b * b;
            s1 = den > 1e-8f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
            s2 = (b * s1 + f) / e;
            if (s2 < 0f) { s2 = 0f; s1 = Mathf.Clamp01(-c / a); }
            else if (s2 > 1f) { s2 = 1f; s1 = Mathf.Clamp01((b - c) / a); }
        }
        Vector3 enRayo = a0 + d1 * s1, enEje = p0 + d2 * s2;
        float dist2 = (enRayo - enEje).sqrMagnitude;
        if (dist2 > r * r) return false;
        float tRayo = tMin + s1 * (tMax - tMin);
        t = Mathf.Max(tMin, tRayo - Mathf.Sqrt(r * r - dist2));
        return true;
    }

    // En el espacio de la caja es un AABB. InverseTransformVector lleva la escala,
    // asi que t sigue siendo la distancia del mundo.
    private static bool CruzaCaja(Transform tr, Vector3 centro, Vector3 tam, Vector3 o, Vector3 d,
                                  float tMin, float tMax, out float t)
    {
        t = 0f;
        Vector3 ol = tr.InverseTransformPoint(o) - centro;
        Vector3 dl = tr.InverseTransformVector(d);
        float entra = tMin, sale = tMax;
        for (int i = 0; i < 3; i++)
        {
            float oi = ol[i], di = dl[i], m = Mathf.Abs(tam[i]) * 0.5f;
            if (Mathf.Abs(di) < 1e-8f)
            {
                if (oi < -m || oi > m) return false;
                continue;
            }
            float t1 = (-m - oi) / di, t2 = (m - oi) / di;
            if (t1 > t2) { float x = t1; t1 = t2; t2 = x; }
            if (t1 > entra) entra = t1;
            if (t2 < sale) sale = t2;
            if (entra > sale) return false;
        }
        t = entra;
        return true;
    }
}
