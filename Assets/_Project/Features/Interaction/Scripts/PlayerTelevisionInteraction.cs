using UnityEngine;

/// <summary>Выбирает доступный телевизор у игрока и включает его по E.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController))]
public sealed class PlayerTelevisionInteraction : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float interactionDistance = 2f;

    [SerializeField]
    private Television[] televisions = System.Array.Empty<Television>();

    [SerializeField]
    private TelevisionDistractions distractions;

    private PlayerInputReader input;
    private CharacterController body;

    /// <summary>Телевизор, к которому относится подсказка и следующее нажатие E.</summary>
    public Television CurrentTarget { get; private set; }

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        body = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (GetComponent<PlayerInteraction>() != null)
        {
            CurrentTarget = null;
            return;
        }
        CurrentTarget =
            Time.timeScale > 0f && distractions != null && distractions.isActiveAndEnabled
                ? FindTarget()
                : null;
        if (
            CurrentTarget != null
            && input.InteractPressed
            && distractions.TryActivate(CurrentTarget)
        )
            CurrentTarget = null;
    }

    private void OnDisable()
    {
        CurrentTarget = null;
    }

    private Television FindTarget()
    {
        Vector3 origin = body.transform.TransformPoint(body.center);
        float rangeSquared = interactionDistance * interactionDistance;
        float bestDistanceSquared = float.PositiveInfinity;
        Television best = null;

        foreach (Television television in televisions)
        {
            if (!distractions.CanActivate(television) || television.InteractionPoint == null)
                continue;

            Vector3 point = television.InteractionPoint.position;
            float distanceSquared = (point - origin).sqrMagnitude;
            if (distanceSquared > rangeSquared || distanceSquared >= bestDistanceSquared)
                continue;

            // Луч идёт из центра капсулы к точке перед корпусом телевизора.
            if (
                Physics.Linecast(
                    origin,
                    point,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
                continue;

            best = television;
            bestDistanceSquared = distanceSquared;
        }

        return best;
    }

    /// <summary>Передаёт телевизоры общему обработчику E вместо отдельного чтения кнопки.</summary>
    public System.Collections.Generic.IEnumerable<IInteractable> GetInteractionTargets()
    {
        foreach (Television television in televisions)
        {
            if (television == null || distractions == null)
                continue;
            Television target = television;
            yield return new InteractionOption(
                target.transform,
                target.InteractionPoint,
                "E — Включить телевизор",
                () => distractions.CanActivate(target),
                () => distractions.TryActivate(target)
            );
        }
    }
}
