using UnityEngine;
using UnityEngine.AI;

public class HoppingEnemy : EnemyBehaviour
{
    [Header("Salto")]
    public float hopCooldown = 1.5f;
    public float hopForce = 6f;

    private float _hopTimer = 0f;
    private Vector3 _velocity;
    private float _gravity = -20f;

    protected override void Awake()
    {
        base.Awake();
        SetSpeed(5f);
        agent.speed = 0f; // el movimiento lo controlamos manualmente
        agent.updatePosition = false;
    }

    protected override void Chase()
    {
        _hopTimer -= Time.deltaTime;

        if (_hopTimer <= 0f)
        {
            Vector3 direction = (player.position - transform.position).normalized;
            _velocity = direction * GetSpeed() * FactorVelocidad;
            _velocity.y = hopForce * (Arrastra ? 0.3f : 1f);   // sin piernas no salta: se impulsa
            _hopTimer = hopCooldown;
        }

        _velocity.y += _gravity * Time.deltaTime;
        controller.Move(_velocity * Time.deltaTime);
        agent.nextPosition = transform.position;

        FaceMovement();
    }

    protected override void Patrol()
    {
        _hopTimer -= Time.deltaTime;

        if (_hopTimer <= 0f)
        {
            SetNewPatrolTarget();
            Vector3 direction = (agent.destination - transform.position).normalized;
            _velocity = direction * (GetSpeed() * 0.5f * FactorVelocidad);
            _velocity.y = hopForce * (Arrastra ? 0.3f : 0.7f);
            _hopTimer = hopCooldown * 1.5f;
        }

        _velocity.y += _gravity * Time.deltaTime;
        controller.Move(_velocity * Time.deltaTime);
        agent.nextPosition = transform.position;

        FaceMovement();
    }

    // Su capsula ya choca con la del jugador
    protected override void MantenerDistancia() { }

    // Este se mueve a mano, y puede que el empujon lo pille en el aire
    protected override void MoverEmpujado(Vector3 paso)
    {
        _velocity = new Vector3(0f, Mathf.Min(0f, _velocity.y) + _gravity * Time.deltaTime, 0f);
        if (controller.isGrounded) _velocity.y = -2f;
        controller.Move(paso + _velocity * Time.deltaTime);
        agent.nextPosition = transform.position;
    }

    // A los demas enemigos los orienta el NavMeshAgent hacia su velocidad. Este
    // tiene el agente a velocidad cero y se mueve a mano, asi que el agente no
    // tiene nada con lo que orientarlo: sin esto se quedaria mirando siempre
    // hacia donde nacio mientras salta en cualquier direccion, o sea de lado.
    private void FaceMovement()
    {
        Vector3 direction = _velocity;
        direction.y = 0f;   // solo el giro horizontal: no debe inclinarse al saltar

        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(direction, Vector3.up);

        // Se gira poco a poco, al mismo ritmo que los demas enemigos
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, target, agent.angularSpeed * Time.deltaTime);
    }
}
