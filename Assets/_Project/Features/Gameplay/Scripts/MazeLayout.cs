using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Хранит области и физические проходы уровня для поиска области и маршрута.</summary>
[DisallowMultipleComponent]
public sealed class MazeLayout : MonoBehaviour
{
    [SerializeField]
    private MazeArea[] areas = Array.Empty<MazeArea>();

    [SerializeField]
    private MazePassage[] passages = Array.Empty<MazePassage>();

    /// <summary>Области уровня в порядке приоритета на общей границе.</summary>
    public IReadOnlyList<MazeArea> Areas => areas;

    /// <summary>Двусторонние проходы между областями уровня.</summary>
    public IReadOnlyList<MazePassage> Passages => passages;

    /// <summary>Возвращает первую подходящую область или null за пределами разметки.</summary>
    public MazeArea FindArea(Vector3 position)
    {
        foreach (MazeArea area in areas)
        {
            if (area != null && area.Contains(position))
                return area;
        }

        return null;
    }

    /// <summary>
    /// Ищет маршрут с наименьшей суммой весов и возвращает проходы от начальной области к целевой.
    /// В одной области маршрут пуст, а расстояние равно нулю.
    /// Если маршрута нет, возвращает false, пустой список и бесконечное расстояние.
    /// </summary>
    public bool TryFindRoute(
        MazeArea start,
        MazeArea target,
        out IReadOnlyList<MazePassage> route,
        out float distance
    )
    {
        return MazeRouteSearch.TryFind(areas, passages, start, target, out route, out distance);
    }

    private void OnDrawGizmosSelected()
    {
        Color previous = Gizmos.color;
        Gizmos.color = Color.cyan;
        foreach (MazeArea area in areas)
        {
            if (area != null)
                area.DrawVolume();
        }

        Gizmos.color = Color.yellow;
        foreach (MazePassage passage in passages)
        {
            if (passage?.First == null || passage.Second == null || passage.Point == null)
                continue;

            Vector3 point = passage.Point.position;
            Gizmos.DrawLine(passage.First.Waypoint, point);
            Gizmos.DrawLine(point, passage.Second.Waypoint);
            Gizmos.DrawSphere(point, 0.16f);
        }

        Gizmos.color = previous;
    }
}

/// <summary>Соединяет две области в обоих направлениях через один физический проход.</summary>
[Serializable]
public sealed class MazePassage
{
    [SerializeField]
    private MazeArea first;

    [SerializeField]
    private MazeArea second;

    [SerializeField]
    private Transform point;

    [SerializeField, Min(0.01f)]
    private float weight = 2f;

    /// <summary>Одна из двух соединённых областей.</summary>
    public MazeArea First => first;

    /// <summary>Другая соединённая область.</summary>
    public MazeArea Second => second;

    /// <summary>Точка пересечения общей границы областей.</summary>
    public Transform Point => point;

    /// <summary>Стоимость прохода в условных единицах акустического расстояния.</summary>
    public float Weight => weight;

    internal bool IsTraversable => point != null && weight > 0f && !float.IsInfinity(weight);

    internal MazeArea GetOtherArea(MazeArea area) =>
        first == area ? second
        : second == area ? first
        : null;
}
