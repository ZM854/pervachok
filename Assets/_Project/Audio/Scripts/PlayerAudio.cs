using UnityEngine;

/// <summary>Воспроизводит шаги игрока и дыхание с учётом задержки.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerNoiseEmitter), typeof(PlayerBreathHold))]
public sealed class PlayerAudio : MonoBehaviour
{
    [SerializeField]
    private AudioSource footsteps;

    [SerializeField]
    private AudioSource breathing;

    [SerializeField]
    private AudioClip walkStep;

    [SerializeField]
    private AudioClip sprintStep;

    private PlayerNoiseEmitter noiseEmitter;
    private PlayerBreathHold breathHold;

    private void Awake()
    {
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        breathHold = GetComponent<PlayerBreathHold>();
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
    }

    private void LateUpdate()
    {
        if (AudioListener.pause)
            return;

        if (breathHold.IsHoldingBreath)
        {
            if (breathing.isPlaying)
                breathing.Stop();
        }
        else if (!breathing.isPlaying)
        {
            breathing.Play();
        }
    }

    private void PlayStep(GameplayNoise noise)
    {
        if (noise.Kind == MazeNoiseKind.Walking)
            footsteps.PlayOneShot(walkStep);
        else if (noise.Kind == MazeNoiseKind.Sprinting)
            footsteps.PlayOneShot(sprintStep);
    }
}
