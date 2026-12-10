using UnityEngine;

/// <summary>Воспроизводит шаги, обычное дыхание и одышку игрока.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerNoiseEmitter), typeof(PlayerBreathHold))]
[RequireComponent(typeof(PlayerStamina))]
public sealed class PlayerAudio : MonoBehaviour
{
    [SerializeField]
    private AudioSource footsteps;

    [SerializeField]
    private AudioSource breathing;

    [SerializeField]
    private AudioSource panting;

    [SerializeField]
    private AudioClip walkStep;

    [SerializeField]
    private AudioClip sprintStep;

    private const float PantStartFraction = 0.25f;
    private const float PantEndFraction = 0.45f;
    private const float BreathingBlendSpeed = 5f;

    private PlayerNoiseEmitter noiseEmitter;
    private PlayerBreathHold breathHold;
    private PlayerStamina stamina;
    private float breathingVolume;
    private float pantingVolume;
    private float pantBlend;
    private bool outOfBreath;

    private void Awake()
    {
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        breathHold = GetComponent<PlayerBreathHold>();
        stamina = GetComponent<PlayerStamina>();
        breathingVolume = breathing.volume;
        if (panting != null)
            pantingVolume = panting.volume;
    }

    private void OnEnable()
    {
        noiseEmitter.GameplayNoiseEmitted += PlayStep;
    }

    private void OnDisable()
    {
        noiseEmitter.GameplayNoiseEmitted -= PlayStep;
        footsteps.Stop();
        breathing.Stop();
        if (panting != null)
            panting.Stop();
        outOfBreath = false;
        pantBlend = 0f;
    }

    private void LateUpdate()
    {
        if (AudioListener.pause)
            return;

        if (breathHold.IsHoldingBreath)
        {
            SetPlaying(breathing, false);
            if (panting != null)
                SetPlaying(panting, false);
            pantBlend = 0f;
            return;
        }

        if (panting == null || panting.clip == null)
        {
            SetPlaying(breathing, true);
            return;
        }

        float reserve = Mathf.Min(
            stamina.CurrentStamina / stamina.MaximumStamina,
            breathHold.AvailableHoldTime / breathHold.HoldDuration
        );
        // Разные пороги входа и выхода сохраняют одышку при начале восстановления.
        outOfBreath = outOfBreath ? reserve < PantEndFraction : reserve <= PantStartFraction;
        pantBlend = Mathf.MoveTowards(
            pantBlend,
            outOfBreath ? 1f : 0f,
            BreathingBlendSpeed * Time.deltaTime
        );
        breathing.volume = breathingVolume * (1f - pantBlend);
        panting.volume = pantingVolume * pantBlend;
        SetPlaying(breathing, pantBlend < 1f);
        SetPlaying(panting, pantBlend > 0f);
    }

    private static void SetPlaying(AudioSource source, bool playing)
    {
        if (playing == source.isPlaying)
            return;
        if (playing)
            source.Play();
        else
            source.Stop();
    }

    private void PlayStep(GameplayNoise noise)
    {
        if (noise.Kind == MazeNoiseKind.Walking)
            footsteps.PlayOneShot(walkStep);
        else if (noise.Kind == MazeNoiseKind.Sprinting)
            footsteps.PlayOneShot(sprintStep);
    }
}
