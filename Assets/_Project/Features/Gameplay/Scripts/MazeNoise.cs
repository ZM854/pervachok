using UnityEngine;

/// <summary>Виды игрового шума в лабиринте.</summary>
public enum MazeNoiseKind
{
    Breathing,
    Walking,
    Sprinting,
    Interaction,
}

/// <summary>Снимок источника шума для расчёта слышимости по графу.</summary>
public readonly struct MazeNoise
{
    public MazeNoise(MazeNoiseKind kind, Vector3 position, MazeArea area, float loudness)
    {
        Kind = kind;
        Position = position;
        Area = area;
        Loudness = loudness;
    }

    /// <summary>Вид шума, по которому слух определяет реакцию.</summary>
    public MazeNoiseKind Kind { get; }

    /// <summary>Мировая позиция источника в момент сигнала.</summary>
    public Vector3 Position { get; }

    /// <summary>Область лабиринта, в которой находился источник.</summary>
    public MazeArea Area { get; }

    /// <summary>Игровая громкость в условных единицах акустического расстояния.</summary>
    public float Loudness { get; }
}
