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
    private MazeArea currentArea;

    /// <summary>Передаёт сигнал из размеченной области при положительной громкости.</summary>
    public event Action<MazeNoise> NoiseEmitted;

    /// <summary>Создаёт разовый сигнал в текущей позиции после выполненного взаимодействия.</summary>
    public void EmitInteractionNoise()
    {
        if (Time.timeScale == 0f || !isActiveAndEnabled || NoiseEmitted == null || layout == null)
            return;

        Vector3 position = transform.position;
        currentArea = layout.FindStableArea(position, currentArea);
        EmitNoise(MazeNoiseKind.Interaction, position, currentArea, interactionLoudness);
    }

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        breathHold = GetComponent<PlayerBreathHold>();
    }

    private void Update()
    {
        if (Time.timeScale == 0f || layout == null)
            return;

        // PlayerMovement уже обработал задержку дыхания и столкновения в текущем кадре.
        Vector3 position = transform.position;
        currentArea = layout.FindStableArea(position, currentArea);
        if (NoiseEmitted == null)
            return;
        if (!breathHold.IsHoldingBreath)
            EmitNoise(MazeNoiseKind.Breathing, position, currentArea, breathingLoudness);

        if (movement.HorizontalVelocity.sqrMagnitude > 0f)
        {
            if (movement.IsSprinting)
                EmitNoise(MazeNoiseKind.Sprinting, position, currentArea, sprintingLoudness);
            else
                EmitNoise(MazeNoiseKind.Walking, position, currentArea, walkingLoudness);
        }
    }

    private void OnDisable()
    {
        currentArea = null;
    }

    private void EmitNoise(MazeNoiseKind kind, Vector3 position, MazeArea area, float loudness)
    {
        if (area != null && loudness > 0f)
            NoiseEmitted?.Invoke(new MazeNoise(kind, position, area, loudness));
    }
}
