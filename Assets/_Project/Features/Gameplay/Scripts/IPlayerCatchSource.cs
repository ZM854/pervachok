using System;

/// <summary>Передаёт игровому координатору сигнал о поимке игрока.</summary>
public interface IPlayerCatchSource
{
    /// <summary>Срабатывает при поимке игрока.</summary>
    event Action PlayerCaught;
}
