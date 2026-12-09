using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Pose de reposo de un jugador mientras esta en la sala de espera: en vez de la
// de apuntar con el arma, una animacion de reposo (CatalogoAspecto.posesSala).
//
// La pone cada maquina a TODOS los jugadores de la sala: es solo aspecto, no va
// por la red. Toma el Animator con un PlayableGraph propio, que manda sobre el
// controlador mientras existe; al quitarla, el controlador sigue donde estaba.
// Mientras tanto se apagan los scripts que doblan el cuerpo hacia donde se
// apunta (mirada, pies y manos procedurales).
[DisallowMultipleComponent]
public class PoseSala : MonoBehaviour
{
    private PlayableGraph _grafo;
    private AnimationClipPlayable _clip;
    private AnimationClip _animacion;
    private readonly List<Behaviour> _apagados = new List<Behaviour>();

    public bool Activa => _grafo.IsValid();

    /// <param name="desfase">0..1: en que punto de la animacion empieza (para que no se muevan todos a la vez)</param>
    public void Poner(AnimationClip clip, float desfase)
    {
        if (clip == null) return;
        if (Activa && _animacion == clip) return;
        Quitar();

        var animator = GetComponent<Animator>();
        if (animator == null || !animator.isActiveAndEnabled) return;

        _animacion = clip;
        _grafo = PlayableGraph.Create("PoseSala_" + name);
        _grafo.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var salida = AnimationPlayableOutput.Create(_grafo, "Pose", animator);
        _clip = AnimationClipPlayable.Create(_grafo, clip);
        _clip.SetApplyFootIK(true);
        _clip.SetTime(Mathf.Repeat(desfase, 1f) * clip.length);
        salida.SetSourcePlayable(_clip);
        _grafo.Play();

        Apagar<PlayerProceduralAim>();
        Apagar<PlayerProceduralFeet>();
        Apagar<PlayerProceduralHands>();
    }

    public void Quitar()
    {
        if (_grafo.IsValid()) _grafo.Destroy();
        _animacion = null;
        foreach (var b in _apagados) if (b != null) b.enabled = true;
        _apagados.Clear();
    }

    void Update()
    {
        // Por si la animacion no viene marcada para repetirse
        if (Activa && _animacion != null && !_animacion.isLooping && _clip.GetTime() >= _animacion.length)
            _clip.SetTime(0);
    }

    void OnDisable() => Quitar();
    void OnDestroy() => Quitar();

    private void Apagar<T>() where T : Behaviour
    {
        var c = GetComponent<T>();
        if (c == null || !c.enabled) return;
        c.enabled = false;
        _apagados.Add(c);
    }
}
