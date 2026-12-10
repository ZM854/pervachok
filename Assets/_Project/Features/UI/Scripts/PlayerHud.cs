using UnityEngine;

/// <summary>Отображает игровые шкалы стамины и дыхания.</summary>
[DisallowMultipleComponent]
public sealed class PlayerHud : MonoBehaviour
{
    [SerializeField]
    private PlayerMovement player;

    [SerializeField]
    private UnityEngine.UI.Image staminaTrack;

    [SerializeField]
    private UnityEngine.UI.Image staminaFill;

    [SerializeField]
    private UnityEngine.UI.Image staminaIcon;

    [SerializeField]
    private UnityEngine.UI.Image breathTrack;

    [SerializeField]
    private UnityEngine.UI.Image breathFill;

    [SerializeField]
    private UnityEngine.UI.Image breathIcon;

    [SerializeField]
    private Color normalColor = new(0.84f, 0.86f, 0.89f);

    [SerializeField]
    private Color lowColor = new(0.9f, 0.27f, 0.3f);

    [SerializeField]
    private Color recoveryColor = new(0.55f, 0.59f, 0.65f);

    [SerializeField, Range(0f, 1f)]
    private float lowThreshold = 0.2f;

    private const float DeniedPulseDuration = 0.7f;
    private const float DeniedPulsesPerSecond = 2f;

    private PlayerStamina stamina;
    private PlayerBreathHold breathHold;
    private Color staminaTrackColor;
    private Color breathTrackColor;
    private float lastDeniedSprint = float.NegativeInfinity;
    private float lastDeniedBreathHold = float.NegativeInfinity;

    private void Awake()
    {
        if (
            player == null
            || staminaTrack == null
            || staminaFill == null
            || staminaIcon == null
            || breathTrack == null
            || breathFill == null
            || breathIcon == null
        )
        {
            Debug.LogWarning("Назначьте игрока и обе шкалы в компоненте PlayerHud.", this);
            enabled = false;
            return;
        }

        stamina = player.GetComponent<PlayerStamina>();
        breathHold = player.GetComponent<PlayerBreathHold>();
        staminaTrackColor = staminaTrack.color;
        breathTrackColor = breathTrack.color;
    }

    private void LateUpdate()
    {
        UpdateStamina();
        UpdateBreath();
    }

    private void UpdateStamina()
    {
        float fraction = Mathf.Clamp01(stamina.CurrentStamina / stamina.MaximumStamina);
        bool recovering = !stamina.CanSprint;
        bool waitingForPress = player.SprintRequested && stamina.RequiresNewSprintPress;
        bool denied = ShowDeniedPulse(recovering, player.SprintRequested, ref lastDeniedSprint);

        staminaFill.fillAmount = fraction;
        staminaFill.color = IndicatorColor(fraction, recovering || waitingForPress, denied);
        staminaIcon.color =
            denied || recovering || waitingForPress ? staminaFill.color
            : player.IsSprinting ? Color.white
            : normalColor;
        staminaTrack.color = TrackColor(staminaTrackColor, staminaFill.color, recovering, denied);
        staminaTrack.gameObject.SetActive(
            player.IsSprinting || fraction < 1f || recovering || waitingForPress
        );
    }

    private void UpdateBreath()
    {
        bool holding = breathHold.IsHoldingBreath;
        bool recovering = !holding && !breathHold.IsReady;
        bool denied = ShowDeniedPulse(
            recovering,
            player.BreathHoldRequested,
            ref lastDeniedBreathHold
        );
        // Запас дыхания продолжает расходоваться на бег, пока идёт блокировка C.
        float fraction = Mathf.Clamp01(breathHold.AvailableHoldTime / breathHold.HoldDuration);

        breathFill.fillAmount = fraction;
        breathFill.color = IndicatorColor(fraction, recovering, denied);
        breathIcon.color = denied || recovering ? breathFill.color : normalColor;
        breathTrack.color = TrackColor(breathTrackColor, breathFill.color, recovering, denied);
        breathTrack.gameObject.SetActive(holding || recovering || fraction < 1f);
    }

    private static bool ShowDeniedPulse(bool recovering, bool requested, ref float lastAttempt)
    {
        if (!recovering)
            lastAttempt = float.NegativeInfinity;
        else if (requested)
            lastAttempt = Time.time;

        return Time.time - lastAttempt < DeniedPulseDuration;
    }

    private Color IndicatorColor(float fraction, bool recovering, bool denied)
    {
        if (denied)
        {
            float pulse =
                0.5f + 0.5f * Mathf.Cos(Time.time * DeniedPulsesPerSecond * 2f * Mathf.PI);
            return Color.Lerp(new Color(0.45f, 0.08f, 0.1f), lowColor, pulse);
        }

        if (recovering)
            return recoveryColor;

        return fraction <= lowThreshold ? lowColor : normalColor;
    }

    private static Color TrackColor(Color original, Color fill, bool recovering, bool denied)
    {
        if (denied)
            return Color.Lerp(original, fill, 0.45f);

        return recovering ? Color.Lerp(original, fill, 0.2f) : original;
    }
}
