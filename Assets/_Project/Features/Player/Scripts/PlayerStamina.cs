using UnityEngine;

/// <summary>Хранит запас стамины игрока и определяет, сколько времени он может бежать.</summary>
public sealed class PlayerStamina : MonoBehaviour
{
    [SerializeField, Min(1f)]
    private float maximumStamina = 100f;

    [SerializeField, Min(0f)]
    private float sprintDrainPerSecond = 15f;

    [SerializeField, Min(0f)]
    private float recoveryPerSecond = 10f;

    [SerializeField, Min(0f)]
    private float breathHoldRecoveryPerSecond = 3f;

    [SerializeField, Min(0f)]
    private float sprintUnlockThreshold = 20f;

    private bool requiresNewSprintPress;

    /// <summary>Текущий запас стамины игрока.</summary>
    public float CurrentStamina { get; private set; }

    /// <summary>Максимальный запас стамины из настроек игрока.</summary>
    public float MaximumStamina => maximumStamina;

    private void Awake()
    {
        CurrentStamina = maximumStamina;
    }

    /// <summary>Обновляет запас и возвращает часть шага, доступную для бега, в секундах.</summary>
    internal float Advance(
        float deltaTime,
        bool sprintRequested,
        bool sprintPressed,
        bool isHoldingBreath = false
    )
    {
        if (
            requiresNewSprintPress
            && sprintPressed
            && CurrentStamina >= Mathf.Min(sprintUnlockThreshold, maximumStamina)
        )
            requiresNewSprintPress = false;

        float sprintTime = 0f;
        if (sprintRequested && !isHoldingBreath && !requiresNewSprintPress && CurrentStamina > 0f)
        {
            float sprintCost = sprintDrainPerSecond * deltaTime;
            if (sprintCost < CurrentStamina)
            {
                CurrentStamina -= sprintCost;
                return deltaTime;
            }

            // После истощения остаток этого же шага идёт на восстановление.
            sprintTime = Mathf.Min(deltaTime, CurrentStamina / sprintDrainPerSecond);
            CurrentStamina = 0f;
            requiresNewSprintPress = true;
        }

        float recoveryRate = isHoldingBreath ? breathHoldRecoveryPerSecond : recoveryPerSecond;
        CurrentStamina = Mathf.Min(
            maximumStamina,
            CurrentStamina + recoveryRate * (deltaTime - sprintTime)
        );
        return sprintTime;
    }
}
