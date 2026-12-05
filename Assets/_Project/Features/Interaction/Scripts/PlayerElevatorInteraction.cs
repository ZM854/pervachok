using UnityEngine;

/// <summary>Выбирает ближайший доступный лифт и открывает его проектным действием Interact.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController))]
public sealed class PlayerElevatorInteraction : MonoBehaviour
{
    [SerializeField]
    private ElevatorDoors[] elevators = System.Array.Empty<ElevatorDoors>();

    [SerializeField, Min(0.1f)]
    private float interactionDistance = 2f;

    private PlayerInputReader input;
    private CharacterController body;

    /// <summary>Лифт, для которого интерфейс показывает подсказку E.</summary>
    public ElevatorDoors CurrentTarget { get; private set; }

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        body = GetComponent<CharacterController>();
    }

    private void Update()
    {
        CurrentTarget = Time.timeScale > 0f ? FindTarget() : null;
        if (CurrentTarget != null && input.InteractPressed && CurrentTarget.TryOpen())
            CurrentTarget = null;
    }

    private void OnDisable()
    {
        CurrentTarget = null;
    }

    private ElevatorDoors FindTarget()
    {
        Vector3 origin = transform.TransformPoint(body.center);
        float bestDistance = interactionDistance * interactionDistance;
        ElevatorDoors best = null;
        foreach (ElevatorDoors elevator in elevators)
        {
            if (elevator == null || !elevator.CanOpen || elevator.InteractionPoint == null)
                continue;

            Vector3 point = elevator.InteractionPoint.position;
            float distance = (point - origin).sqrMagnitude;
            if (distance > bestDistance)
                continue;

            // Точка находится перед створками: сами двери не перекрывают подсказку.
            if (
                Physics.Linecast(
                    origin,
                    point,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
                continue;

            best = elevator;
            bestDistance = distance;
        }

        return best;
    }
}
