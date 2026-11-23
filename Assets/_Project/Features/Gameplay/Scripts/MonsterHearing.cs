using System;
using UnityEngine;

/// <summary>Определяет, какие сигналы игрока слышны монстру по графу лабиринта.</summary>
[DisallowMultipleComponent]
public sealed class MonsterHearing : MonoBehaviour
{
    [SerializeField]
    private MazeLayout layout;

    [SerializeField]
    private PlayerNoiseEmitter playerNoise;

    private MazeArea lastListenerArea;
    private MazeArea lastSourceArea;
    private MazeArea currentArea;
    private float acousticDistance;

    /// <summary>Передаёт услышанный сигнал в момент его получения.</summary>
    public event Action<MazeNoise> NoiseHeard;

    internal MazeLayout Layout => layout;

    internal PlayerNoiseEmitter PlayerNoise => playerNoise;

    /// <summary>Возвращает устойчивую область монстра для слуха и приближения.</summary>
    internal MazeArea CurrentArea => currentArea;

    private void OnEnable()
    {
        UpdateArea();
        if (playerNoise != null)
            playerNoise.NoiseEmitted += Hear;
    }

    private void OnDisable()
    {
        if (playerNoise != null)
            playerNoise.NoiseEmitted -= Hear;

        lastListenerArea = null;
        lastSourceArea = null;
        currentArea = null;
    }

    private void LateUpdate()
    {
        if (Time.timeScale == 0f)
            return;

        // Область обновляется после движения, даже когда игрок задерживает дыхание.
        UpdateArea();
    }

    private void UpdateArea()
    {
        currentArea =
            layout != null ? layout.FindStableArea(transform.position, currentArea) : null;
    }

    private void Hear(MazeNoise noise)
    {
        if (Time.timeScale == 0f || layout == null || noise.Area == null)
            return;

        UpdateArea();
        MazeArea listenerArea = currentArea;
        if (listenerArea == null)
            return;

        // Шаги и дыхание из одной области используют то же расстояние, пока области не сменились.
        if (listenerArea != lastListenerArea || noise.Area != lastSourceArea)
        {
            lastListenerArea = listenerArea;
            lastSourceArea = noise.Area;
            layout.TryFindRoute(listenerArea, noise.Area, out _, out acousticDistance);
        }

        // Дыхание даёт фоновый ориентир во всей достижимой части лабиринта.
        if (
            !float.IsPositiveInfinity(acousticDistance)
            && (noise.Kind == MazeNoiseKind.Breathing || noise.Loudness > acousticDistance)
        )
            NoiseHeard?.Invoke(noise);
    }
}
