using System.Collections.Generic;

/// <summary>Выбирает опорные области для фонового приближения по слышимому дыханию.</summary>
internal static class MonsterApproach
{
    internal static MazeArea ChooseArea(
        MazeLayout layout,
        MazeArea current,
        MazeArea heard,
        float radius,
        ref MazeArea previousPatrolArea
    )
    {
        if (!layout.TryFindRoute(current, heard, out var route, out float distance))
            return null;

        if (distance > radius)
        {
            previousPatrolArea = null;
            return FindFirstAreaInRadius(current, route, distance, radius);
        }

        MazeArea next = FindPatrolArea(layout, current, heard, previousPatrolArea, radius);
        if (next != null)
            previousPatrolArea = current;
        return next;
    }

    private static MazeArea FindFirstAreaInRadius(
        MazeArea current,
        IReadOnlyList<MazePassage> route,
        float distance,
        float radius
    )
    {
        foreach (MazePassage passage in route)
        {
            current = passage.GetOtherArea(current);
            distance -= passage.Weight;
            if (distance <= radius)
                break;
        }

        return current;
    }

    private static MazeArea FindPatrolArea(
        MazeLayout layout,
        MazeArea current,
        MazeArea heard,
        MazeArea previousPatrolArea,
        float radius
    )
    {
        MazeArea bestArea = null;
        int bestPriority = -1;
        foreach (MazePassage passage in layout.Passages)
        {
            if (passage == null || !passage.IsTraversable)
                continue;

            MazeArea neighbor = passage.GetOtherArea(current);
            if (
                neighbor == null
                || neighbor == current
                || !layout.TryFindRoute(neighbor, heard, out _, out float distance)
                || distance > radius
            )
                continue;

            // По возможности остаёмся в соседних с игроком областях и меняем участок обхода.
            int priority = (neighbor == heard ? 0 : 2) + (neighbor == previousPatrolArea ? 0 : 1);
            if (priority > bestPriority)
            {
                bestArea = neighbor;
                bestPriority = priority;
            }
        }

        return bestArea;
    }
}
