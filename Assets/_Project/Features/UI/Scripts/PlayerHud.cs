using UnityEngine;
using UnityEngine.UI;

/// <summary>Отображает игровые шкалы стамины и дыхания.</summary>
[DisallowMultipleComponent]
public sealed class PlayerHud : MonoBehaviour
{
    [SerializeField]
    private PlayerMovement player;

    [SerializeField]
    private GameObject staminaRow;

    [SerializeField]
    private Image staminaFill;

    [SerializeField]
    private GameObject breathRow;

    [SerializeField]
    private Image breathFill;

    [SerializeField]
    private Color normalColor = new(0.84f, 0.86f, 0.89f);

    [SerializeField]
    private Color lowColor = new(0.9f, 0.27f, 0.3f);

    [SerializeField]
    private Color recoveryColor = new(0.55f, 0.59f, 0.65f);

    [SerializeField, Range(0f, 1f)]
    private float lowThreshold = 0.2f;

    private PlayerStamina stamina;
    private PlayerBreathHold breathHold;

    private void Awake()
    {
        if (
            player == null
            || staminaRow == null
            || staminaFill == null
            || breathRow == null
            || breathFill == null
        )
        {
            Debug.LogWarning("Назначьте игрока и обе шкалы в компоненте PlayerHud.", this);
            enabled = false;
            return;
        }

        stamina = player.GetComponent<PlayerStamina>();
        breathHold = player.GetComponent<PlayerBreathHold>();
    }

    private void LateUpdate()
    {
        float staminaFraction = Mathf.Clamp01(stamina.CurrentStamina / stamina.MaximumStamina);
        bool showStamina = player.IsSprinting || stamina.CurrentStamina < stamina.MaximumStamina;
        staminaFill.fillAmount = staminaFraction;
        staminaFill.color = staminaFraction <= lowThreshold ? lowColor : normalColor;
        staminaRow.SetActive(showStamina);

        bool isHolding = breathHold.IsHoldingBreath;
        bool isRecovering = breathHold.RemainingCooldownTime > 0f;
        bool hasBreathDeficit = breathHold.AvailableHoldTime < breathHold.HoldDuration;
        if (isHolding)
        {
            float breathFraction = Mathf.Clamp01(breathHold.RemainingHoldTime / breathHold.HoldDuration);
            breathFill.fillAmount = breathFraction;
            breathFill.color = breathFraction <= lowThreshold ? lowColor : normalColor;
        }
        else if (isRecovering || hasBreathDeficit)
        {
            breathFill.fillAmount = Mathf.Clamp01(
                breathHold.AvailableHoldTime / breathHold.HoldDuration
            );
            breathFill.color = player.IsSprinting ? normalColor : recoveryColor;
        }

        breathRow.SetActive(isHolding || isRecovering || hasBreathDeficit);
    }
}
