using System;
using UnityEngine;

/// <summary>Передаёт игровые сигналы дыхания, шагов и взаимодействия игрока.</summary>
[DefaultExecutionOrder(1)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerBreathHold))]
public sealed class PlayerNoiseEmitter : MonoBehaviour
{
    [SerializeField]
    private MazeLayout layout;

    [SerializeField, Min(0f)]
    private float breathingLoudness = 1f;

    [SerializeField, Min(0f)]
    private float walkingLoudness = 2f;

    [SerializeField, Min(0f)]
    private float interactionLoudness = 4f;

    [SerializeField, Min(0f)]
    private float sprintingLoudness = 6f;

    private PlayerMovement movement;
    private PlayerBreathHold breathHold;

    /// <summary>Передаёт сигнал из размеченной области при положительной громкости.</summary>
    public event Action<MazeNoise> NoiseEmitted;

    /// <summary>Создаёт разовый сигнал в текущей позиции после выполненного взаимодействия.</summary>
    public void EmitInteractionNoise()
    {
        if (!isActiveAndEnabled || NoiseEmitted == null || layout == null)
            return;

        Vector3 position = transform.position;
        EmitNoise(
            MazeNoiseKind.Interaction,
            position,
            layout.FindArea(position),
            interactionLoudness
        );
    }

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        breathHold = GetComponent<PlayerBreathHold>();
    }

    private void Update()
    {
        if (NoiseEmitted == null || layout == null)
            return;

        // PlayerMovement уже обработал задержку дыхания и столкновения в текущем кадре.
        Vector3 position = transform.position;
        MazeArea area = layout.FindArea(position);
        if (!breathHold.IsHoldingBreath)
            EmitNoise(MazeNoiseKind.Breathing, position, area, breathingLoudness);

        if (movement.HorizontalVelocity.sqrMagnitude > 0f)
        {
            if (movement.IsSprinting)
                EmitNoise(MazeNoiseKind.Sprinting, position, area, sprintingLoudness);
            else
                EmitNoise(MazeNoiseKind.Walking, position, area, walkingLoudness);
        }
    }

    private void EmitNoise(MazeNoiseKind kind, Vector3 position, MazeArea area, float loudness)
    {
        if (area != null && loudness > 0f)
            NoiseEmitted?.Invoke(new MazeNoise(kind, position, area, loudness));
    }
}
