using UnityEngine;

// El cuerpo de un enemigo se vence hacia atras al recibir un empujon y vuelve.
//
// No hay animacion para esto en ningun modelo, asi que se inclina el esqueleto
// entero sobre los pies, encima de lo que deje el Animator. En Update se deshace,
// para que la inclinacion no se vaya sumando. Se pone solo, en cada maquina.
public class Tambaleo : MonoBehaviour
{
    private const float Grados = 26f;

    private EnemyBehaviour _enemigo;
    private Transform _esqueleto;
    private CharacterController _cuerpo;
    private Vector3 _eje, _posicion;
    private Quaternion _giro;
    private float _t, _dura;
    private bool _tocado;

    public static void Dar(EnemyBehaviour enemigo, Vector3 direccion, float segundos)
    {
        var t = enemigo.GetComponent<Tambaleo>();
        if (t == null) t = enemigo.gameObject.AddComponent<Tambaleo>();
        t.Empezar(enemigo, direccion, segundos);
    }

    private void Empezar(EnemyBehaviour enemigo, Vector3 direccion, float segundos)
    {
        if (_esqueleto == null)
        {
            _enemigo = enemigo;
            _cuerpo = GetComponent<CharacterController>();
            // La raiz del esqueleto: el antepasado de los huesos que cuelga del enemigo
            var malla = GetComponentInChildren<SkinnedMeshRenderer>();
            if (malla == null) return;
            var hueso = malla.rootBone != null ? malla.rootBone : malla.bones.Length > 0 ? malla.bones[0] : null;
            while (hueso != null && hueso.parent != null && hueso.parent != transform) hueso = hueso.parent;
            if (hueso == null || hueso.parent != transform) return;
            _esqueleto = hueso;
        }
        _eje = Vector3.Cross(Vector3.up, direccion);
        _dura = Mathf.Max(0.1f, segundos);
        _t = 0f;
        enabled = true;
    }

    private void Update()
    {
        if (!_tocado) return;
        _tocado = false;
        if (_enemigo.IsDead) { enabled = false; return; }     // ahora es del ragdoll
        _esqueleto.localPosition = _posicion;
        _esqueleto.localRotation = _giro;
    }

    private void LateUpdate()
    {
        _t += Time.deltaTime;
        if (_esqueleto == null || _enemigo.IsDead || _t >= _dura) { enabled = false; return; }

        // Atras de golpe, y se va recuperando con un par de vaivenes
        float s = _t / _dura;
        float grados = Grados * Mathf.SmoothStep(0f, 1f, _t / 0.1f) * (1f - s) * (0.65f + 0.35f * Mathf.Cos(s * Mathf.PI * 4f));

        _posicion = _esqueleto.localPosition;
        _giro = _esqueleto.localRotation;
        _tocado = true;
        Vector3 pies = _cuerpo != null ? transform.TransformPoint(_cuerpo.center) + Vector3.down * _cuerpo.height * 0.5f : transform.position;
        _esqueleto.RotateAround(pies, _eje, grados);
    }
}
