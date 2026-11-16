using System;
using System.Collections.Generic;

/// <summary>Вычисляет кратчайший маршрут в графе областей алгоритмом Дейкстры.</summary>
internal static class MazeRouteSearch
{
    internal static bool TryFind(
        MazeArea[] areas,
        MazePassage[] passages,
        MazeArea start,
        MazeArea target,
        out IReadOnlyList<MazePassage> route,
        out float distance
    )
    {
        route = Array.Empty<MazePassage>();
        distance = float.PositiveInfinity;
        if (start == null || target == null)
            return false;

        int startIndex = Array.IndexOf(areas, start);
        int targetIndex = Array.IndexOf(areas, target);
        if (startIndex < 0 || targetIndex < 0)
            return false;

        if (startIndex == targetIndex)
        {
            distance = 0f;
            return true;
        }

        var distances = new float[areas.Length];
        Array.Fill(distances, float.PositiveInfinity);
        distances[startIndex] = 0f;
        var settled = new bool[areas.Length];
        var previousAreas = new int[areas.Length];
        var previousPassages = new MazePassage[areas.Length];

        int currentIndex = startIndex;
        while (currentIndex != targetIndex)
        {
            settled[currentIndex] = true;
            MazeArea current = areas[currentIndex];

            foreach (MazePassage passage in passages)
            {
                if (
                    passage?.Point == null
                    || !(passage.Weight > 0f)
                    || float.IsInfinity(passage.Weight)
                )
                    continue;

                MazeArea neighbor =
                    passage.First == current ? passage.Second
                    : passage.Second == current ? passage.First
                    : null;
                if (neighbor == null)
                    continue;

                int neighborIndex = Array.IndexOf(areas, neighbor);
                if (neighborIndex < 0 || settled[neighborIndex])
                    continue;

                float candidate = distances[currentIndex] + passage.Weight;
                if (candidate >= distances[neighborIndex])
                    continue;

                distances[neighborIndex] = candidate;
                previousAreas[neighborIndex] = currentIndex;
                previousPassages[neighborIndex] = passage;
            }

            currentIndex = FindClosestUnsettled(distances, settled);
            if (currentIndex < 0)
                return false;
        }

        var orderedPassages = new List<MazePassage>();
        for (int index = targetIndex; index != startIndex; index = previousAreas[index])
            orderedPassages.Add(previousPassages[index]);
        orderedPassages.Reverse();

        route = orderedPassages;
        distance = distances[targetIndex];
        return true;
    }

    private static int FindClosestUnsettled(float[] distances, bool[] settled)
    {
        int closestIndex = -1;
        float closestDistance = float.PositiveInfinity;
        for (int index = 0; index < distances.Length; index++)
        {
            if (settled[index] || distances[index] >= closestDistance)
                continue;

            // При равных расстояниях сохраняем порядок областей в разметке уровня.
            closestIndex = index;
            closestDistance = distances[index];
        }

        return closestIndex;
    }
}
