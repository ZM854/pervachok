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
    private float acousticDistance;

    /// <summary>Передаёт услышанный сигнал в момент его получения.</summary>
    public event Action<MazeNoise> NoiseHeard;

    internal MazeLayout Layout => layout;

    internal PlayerNoiseEmitter PlayerNoise => playerNoise;

    private void OnEnable()
    {
        if (playerNoise != null)
            playerNoise.NoiseEmitted += Hear;
    }

    private void OnDisable()
    {
        if (playerNoise != null)
            playerNoise.NoiseEmitted -= Hear;

        lastListenerArea = null;
        lastSourceArea = null;
    }

    private void Hear(MazeNoise noise)
    {
        if (layout == null || noise.Area == null)
            return;

        MazeArea listenerArea = layout.FindArea(transform.position);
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
