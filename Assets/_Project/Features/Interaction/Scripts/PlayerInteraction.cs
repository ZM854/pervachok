using System.Collections.Generic;
using UnityEngine;

/// <summary>Выбирает единственную видимую цель E для предметов, телевизоров и лифта.</summary>
[DefaultExecutionOrder(5)]
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController))]
public sealed class PlayerInteraction : MonoBehaviour
{
    [SerializeField, Min(0.1f)]
    private float interactionDistance = 2.2f;
    private readonly List<IInteractable> targets = new();
    private PlayerInputReader input;
    private CharacterController body;
    private PlayerMovement movement;
    public IInteractable CurrentTarget { get; private set; }
    public CookingInventory Inventory { get; private set; }
    public DormitoryIntroScenario Scenario { get; private set; }
    public string Prompt => CurrentTarget?.GetPrompt(this) ?? string.Empty;
    public bool InteractionEnabled { get; set; } = true;

    private void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        body = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        Inventory = GetComponent<CookingInventory>();
    }

    /// <summary>Подключает только цели текущей сцены, без поиска объектов каждый кадр.</summary>
    public void Initialize(DormitoryIntroScenario scenario, IEnumerable<IInteractable> sceneTargets)
    {
        Scenario = scenario;
        Inventory = GetComponent<CookingInventory>();
        targets.Clear();
        targets.AddRange(sceneTargets);
    }

    private void Update()
    {
        CurrentTarget = null;
        if (Time.timeScale <= 0f || !input.IsGameplayInputEnabled || !InteractionEnabled)
            return;
        Vector3 origin = transform.TransformPoint(body.center);
        Vector3 viewForward =
            movement != null ? movement.ViewRotation * Vector3.forward : transform.forward;
        float bestScore = float.PositiveInfinity;
        foreach (IInteractable target in targets)
        {
            if (target is Object unityObject && unityObject == null)
                continue;
            if (target.InteractionPoint == null || !target.CanInteract(this))
                continue;
            Vector3 offset = target.InteractionPoint.position - origin;
            float distance = offset.magnitude;
            if (distance > interactionDistance)
                continue;
            // Игнорируем коллайдер самой цели, но не стены и соседнюю мебель.
            bool blocked = false;
            foreach (
                RaycastHit hit in Physics.RaycastAll(
                    origin,
                    offset.normalized,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (hit.transform.IsChildOf(transform))
                    continue;
                Transform owner =
                    target is Component component ? component.transform
                    : target is InteractionOption option ? option.Owner
                    : target.InteractionPoint;
                if (hit.transform.IsChildOf(owner) || owner.IsChildOf(hit.transform))
                    continue;
                blocked = true;
                break;
            }
            if (blocked)
                continue;
            float score = distance + (1f - Vector3.Dot(viewForward, offset.normalized)) * 0.3f;
            if (score >= bestScore)
                continue;
            bestScore = score;
            CurrentTarget = target;
        }
        if (CurrentTarget != null && input.InteractPressed)
        {
            IInteractable selected = CurrentTarget;
            CurrentTarget = null;
            selected.Interact(this);
        }
    }

    private void OnDisable() => CurrentTarget = null;
}
