using UnityEngine;

/// <summary>Показывает готовность дыхания и отсчитывает время текущего состояния.</summary>
public sealed class BreathHudIndicator : MonoBehaviour
{
    [SerializeField]
    private TMPro.TMP_Text label;

    [SerializeField]
    private PlayerBreathHold breathHold;

    private enum BreathState
    {
        Unavailable,
        Ready,
        Holding,
        Recovering,
    }

    private BreathState displayedState;
    private int displayedTenths = -1;

    private void LateUpdate()
    {
        if (label == null)
            return;

        if (breathHold == null)
        {
            Show(BreathState.Unavailable, 0f);
            return;
        }

        if (breathHold.IsHoldingBreath)
            Show(BreathState.Holding, breathHold.RemainingHoldTime);
        else if (breathHold.IsReady)
            Show(BreathState.Ready, 0f);
        else
            Show(BreathState.Recovering, breathHold.RemainingCooldownTime);
    }

    private void Show(BreathState state, float seconds)
    {
        int tenths = Mathf.CeilToInt(seconds * 10f);
        if (state == displayedState && tenths == displayedTenths)
            return;

        displayedState = state;
        displayedTenths = tenths;
        label.text = state switch
        {
            BreathState.Ready => "Дыхание: готово",
            BreathState.Holding => $"Задержка: {tenths / 10},{tenths % 10} с",
            BreathState.Recovering => $"Восстановление: {tenths / 10},{tenths % 10} с",
            _ => "Дыхание: —",
        };
    }
}
