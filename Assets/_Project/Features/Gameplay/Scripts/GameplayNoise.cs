using UnityEngine;

/// <summary>Игровой шум в мировой позиции с множителем дальности для своего типа.</summary>
public readonly struct GameplayNoise
{
    /// <summary>Создаёт снимок источника игрового шума.</summary>
    public GameplayNoise(MazeNoiseKind kind, Vector3 position, float strength = 1f)
    {
        Kind = kind;
        Position = position;
        Strength = strength;
    }

    /// <summary>Тип сигнала для выбора базовой дальности слуха.</summary>
    public MazeNoiseKind Kind { get; }

    /// <summary>Мировая позиция источника у пола в момент сигнала.</summary>
    public Vector3 Position { get; }

    /// <summary>Множитель игровой дальности. Значение 1 соответствует базовой дальности.</summary>
    public float Strength { get; }
}
