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

    [SerializeField, Min(0.1f)]
    private float stepDistance = 0.9f;

    [SerializeField, Min(0.05f)]
    private float breathInterval = 0.25f;

    private PlayerMovement movement;
    private PlayerBreathHold breathHold;
    private MazeArea currentArea;
    private float distanceSinceStep;
    private float nextBreathTime;

    /// <summary>Передаёт сигнал из размеченной области при положительной громкости.</summary>
    public event Action<MazeNoise> NoiseEmitted;

    /// <summary>Передаёт игровой шум из мировой позиции независимо от разметки областей.</summary>
    public event Action<GameplayNoise> GameplayNoiseEmitted;

    /// <summary>Создаёт разовый сигнал в текущей позиции после выполненного взаимодействия.</summary>
    public void EmitInteractionNoise()
    {
        if (Time.timeScale == 0f || !isActiveAndEnabled)
            return;

        Vector3 position = transform.position;
        GameplayNoiseEmitted?.Invoke(new GameplayNoise(MazeNoiseKind.Interaction, position));
        if (NoiseEmitted == null || layout == null)
            return;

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
        if (Time.timeScale == 0f)
            return;

        // PlayerMovement уже обработал задержку дыхания и столкновения в текущем кадре.
        Vector3 position = transform.position;
        if (GameplayNoiseEmitted is { } publish)
            EmitGameplayNoise(position, publish);
        if (layout == null)
            return;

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
        distanceSinceStep = 0f;
        nextBreathTime = 0f;
    }

    private void EmitGameplayNoise(Vector3 position, Action<GameplayNoise> publish)
    {
        if (breathHold.IsHoldingBreath)
        {
            nextBreathTime = 0f;
        }
        else if (Time.time >= nextBreathTime)
        {
            nextBreathTime = Time.time + breathInterval;
            publish(new GameplayNoise(MazeNoiseKind.Breathing, position));
        }

        Vector3 displacement = movement.HorizontalVelocity * Time.deltaTime;
        float distance = displacement.magnitude;
        if (distance <= 0f)
            return;

        float stride = Mathf.Max(0.1f, stepDistance);
        float untilStep = stride - Mathf.Clamp(distanceSinceStep, 0f, stride);
        MazeNoiseKind kind = movement.IsSprinting ? MazeNoiseKind.Sprinting : MazeNoiseKind.Walking;
        Vector3 start = position - displacement;
        // Даже за длинный кадр каждый шаг получает позицию своего пересечения порога.
        while (untilStep <= distance)
        {
            Vector3 stepPosition = start + displacement * (untilStep / distance);
            publish(new GameplayNoise(kind, stepPosition));
            untilStep += stride;
        }

        distanceSinceStep = distance + stride - untilStep;
    }

    private void EmitNoise(MazeNoiseKind kind, Vector3 position, MazeArea area, float loudness)
    {
        if (area != null && loudness > 0f)
            NoiseEmitted?.Invoke(new MazeNoise(kind, position, area, loudness));
    }
}
