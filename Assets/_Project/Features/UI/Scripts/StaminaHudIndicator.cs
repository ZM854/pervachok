using UnityEngine;

/// <summary>Показывает запас стамины и доступность бега.</summary>
public sealed class StaminaHudIndicator : MonoBehaviour
{
    [SerializeField]
    private TMPro.TMP_Text label;

    [SerializeField]
    private PlayerStamina stamina;

    [SerializeField]
    private PlayerMovement movement;

    private int displayedStamina = -1;
    private int displayedMaximum = -1;
    private bool displayedCanSprint;

    private void LateUpdate()
    {
        if (label == null)
            return;

        if (stamina == null || movement == null)
        {
            label.text = "Стамина: —";
            displayedStamina = -1;
            return;
        }

        int current = Mathf.RoundToInt(stamina.CurrentStamina);
        int maximum = Mathf.RoundToInt(stamina.MaximumStamina);
        bool canSprint = movement.CanSprint;
        if (
            current == displayedStamina
            && maximum == displayedMaximum
            && canSprint == displayedCanSprint
        )
            return;

        displayedStamina = current;
        displayedMaximum = maximum;
        displayedCanSprint = canSprint;
        label.text = canSprint
            ? $"Стамина: {current} / {maximum}"
            : $"Стамина: {current} / {maximum}   •   Бег недоступен";
    }
}
