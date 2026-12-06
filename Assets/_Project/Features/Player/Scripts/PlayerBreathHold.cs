using UnityEngine;

/// <summary>Управляет временем задержки дыхания и паузой перед следующим удержанием.</summary>
public sealed class PlayerBreathHold : MonoBehaviour
{
    [SerializeField, Min(0.01f)]
    private float holdDuration = 5f;

    [SerializeField, Min(0f)]
    private float cooldownDuration = 2f;

    private float cooldownRemaining;

    /// <summary>Максимальная длительность задержки дыхания в секундах.</summary>
    public float HoldDuration => holdDuration;

    /// <summary>Полная длительность восстановления дыхания в секундах.</summary>
    public float CooldownDuration => cooldownDuration;

    /// <summary>Показывает, задержано ли дыхание в конце текущего шага.</summary>
    public bool IsHoldingBreath => RemainingHoldTime > 0f;

    /// <summary>Оставшееся время активной задержки в секундах.</summary>
    public float RemainingHoldTime { get; private set; }

    /// <summary>Оставшееся время восстановления дыхания в секундах.</summary>
    public float RemainingCooldownTime => cooldownRemaining;

    /// <summary>Показывает, можно ли начать задержку новым нажатием.</summary>
    public bool IsReady => !IsHoldingBreath && cooldownRemaining <= 0f;

    /// <summary>Обновляет таймеры и возвращает часть шага с задержанным дыханием в секундах.</summary>
    internal float Advance(float deltaTime, bool held, bool pressed, bool released)
    {
        if (IsHoldingBreath && (!held || released))
        {
            RemainingHoldTime = 0f;
            cooldownRemaining = cooldownDuration;
        }
        else if (held && pressed && IsReady)
        {
            RemainingHoldTime = holdDuration;
        }

        float heldTime = Mathf.Min(RemainingHoldTime, deltaTime);
        if (IsHoldingBreath)
        {
            RemainingHoldTime -= heldTime;
            if (!IsHoldingBreath)
                cooldownRemaining = cooldownDuration;
        }

        // После истечения лимита пауза начинается в оставшейся части того же шага.
        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - (deltaTime - heldTime));
        return heldTime;
    }
}
