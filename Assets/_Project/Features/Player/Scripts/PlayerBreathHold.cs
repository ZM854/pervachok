using UnityEngine;

/// <summary>Управляет временем задержки дыхания и паузой перед следующим удержанием.</summary>
public sealed class PlayerBreathHold : MonoBehaviour
{
    [SerializeField, Min(0.01f)]
    private float holdDuration = 5f;

    [SerializeField, Min(0f)]
    private float cooldownDuration = 2f;

    [SerializeField, Min(0f)]
    private float sprintBreathDrainPerSecond = 1f;

    [SerializeField, Min(1f)]
    private float recoveryDurationMultiplier = 2f;

    private float cooldownRemaining;

    /// <summary>Восстанавливает дыхание, не создавая нового нажатия C.</summary>
    public void Restore(float available, float cooldown)
    {
        AvailableHoldTime = Mathf.Clamp(available, 0f, holdDuration);
        cooldownRemaining = Mathf.Max(0f, cooldown);
        RemainingHoldTime = 0f;
    }

    /// <summary>Запас дыхания в секундах, общий для бега и задержки дыхания.</summary>
    public float AvailableHoldTime { get; private set; }

    private void Awake()
    {
        AvailableHoldTime = holdDuration;
    }

    /// <summary>Максимальная длительность задержки дыхания в секундах.</summary>
    public float HoldDuration => holdDuration;

    /// <summary>Полная длительность восстановления дыхания в секундах.</summary>
    public float CooldownDuration => cooldownDuration * recoveryDurationMultiplier;

    /// <summary>Показывает, задержано ли дыхание в конце текущего шага.</summary>
    public bool IsHoldingBreath => RemainingHoldTime > 0f;

    /// <summary>Оставшееся время активной задержки в секундах.</summary>
    public float RemainingHoldTime { get; private set; }

    /// <summary>Оставшееся время восстановления дыхания в секундах.</summary>
    public float RemainingCooldownTime => cooldownRemaining;

    /// <summary>Показывает, можно ли начать задержку новым нажатием.</summary>
    public bool IsReady => !IsHoldingBreath && cooldownRemaining <= 0f && AvailableHoldTime > 0f;

    /// <summary>Обновляет таймеры и возвращает часть шага с задержанным дыханием в секундах.</summary>
    internal float Advance(
        float deltaTime,
        bool held,
        bool pressed,
        bool released,
        bool recover = true
    )
    {
        if (IsHoldingBreath && (!held || released))
        {
            RemainingHoldTime = 0f;
            cooldownRemaining = CooldownDuration;
        }
        else if (held && pressed && IsReady)
        {
            RemainingHoldTime = AvailableHoldTime;
        }

        float heldTime = Mathf.Min(RemainingHoldTime, deltaTime);
        if (IsHoldingBreath)
        {
            RemainingHoldTime -= heldTime;
            AvailableHoldTime = RemainingHoldTime;
            if (!IsHoldingBreath)
                cooldownRemaining = CooldownDuration;
        }

        // После истечения лимита пауза начинается в оставшейся части того же шага.
        if (recover)
            Recover(deltaTime - heldTime);
        return heldTime;
    }

    /// <summary>Расходует дыхание за время бега и восстанавливает его только вне бега и удержания C.</summary>
    internal void AdvanceExertion(float sprintTime, float recoveryTime)
    {
        AvailableHoldTime = Mathf.Max(
            0f,
            AvailableHoldTime - Mathf.Max(0f, sprintTime) * sprintBreathDrainPerSecond
        );
        Recover(recoveryTime);
    }

    private void Recover(float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
        AvailableHoldTime =
            CooldownDuration > 0f
                ? Mathf.Min(
                    holdDuration,
                    AvailableHoldTime + holdDuration / CooldownDuration * deltaTime
                )
                : holdDuration;
    }
}
