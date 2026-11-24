using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Находит области по NavMesh и выбирает достижимые цели монстра.</summary>
internal sealed class LevelMonsterNavigation
{
    private const int AreaQueriesPerFrame = 4;
    private const float MinimumPatrolLeg = 2f;
    private const float RetreatBacktrackPenalty = 12f;

    private readonly NavMeshAgent agent;
    private readonly LevelNavigationQueries geometry;
    private readonly NavMeshQueryFilter filter;
    private readonly List<Vector3> anchors = new();
    private readonly float[] distancesFromArea;
    private readonly NavMeshPath path = new();
    private readonly Plane[] cameraFrustum = new Plane[6];

    private int playerArea = -1;
    private int preparedCount;
    private int previousPatrolAnchor = -1;
    private int checkedArea;
    private Vector3 retreatHeading;

    internal LevelMonsterNavigation(NavMeshAgent agent, Transform environment)
    {
        this.agent = agent;
        geometry = new LevelNavigationQueries(environment);
        filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask,
        };

        foreach (
            LevelNavigationAnchor anchor in environment.GetComponentsInChildren<LevelNavigationAnchor>()
        )
        {
            if (geometry.TryProject(anchor.transform.position, filter, out Vector3 position))
                anchors.Add(position);
        }

        distancesFromArea = new float[anchors.Count];
    }

    internal bool RefreshPlayerArea(Vector3 position)
    {
        int area = FindArea(position);
        if (area < 0 || area == playerArea)
            return false;

        playerArea = area;
        preparedCount = 0;
        return true;
    }

    internal bool PreparePatrol()
    {
        if (playerArea < 0)
            return false;

        // Расстояния между опорами пересчитываются частями при смене области игрока.
        int end = Mathf.Min(anchors.Count, preparedCount + AreaQueriesPerFrame);
        for (; preparedCount < end; preparedCount++)
            distancesFromArea[preparedCount] = MeasureDistance(
                anchors[playerArea],
                anchors[preparedCount]
            );

        return preparedCount == anchors.Count;
    }

    internal float DistanceToPlayerArea() =>
        MeasureDistance(agent.nextPosition, anchors[playerArea]);

    internal bool TryPassThroughPlayerArea() => TrySetPath(anchors[playerArea]);

    internal bool TryChoosePatrolTarget(Vector2 range, float currentDistance, bool inRange)
    {
        float desiredDistance = inRange ? Random.Range(range.x, range.y) : range.y;
        Vector3 start = agent.nextPosition;
        int bestAnchor = -1;
        float bestScore = float.PositiveInfinity;
        for (int i = 0; i < anchors.Count; i++)
        {
            float distance = distancesFromArea[i];
            if (
                i == playerArea
                || (anchors[i] - start).sqrMagnitude < MinimumPatrolLeg * MinimumPatrolLeg
                || (currentDistance < range.x && distance <= currentDistance)
            )
                continue;

            float score = Mathf.Abs(distance - desiredDistance);
            if (distance < range.x || distance > range.y)
                score += range.y - range.x;
            if (i == previousPatrolAnchor)
                score += MinimumPatrolLeg * 4f;

            if (score < bestScore)
            {
                bestScore = score;
                bestAnchor = i;
            }
        }

        if (bestAnchor < 0)
            return false;
        if (!TrySetPath(anchors[bestAnchor]))
        {
            distancesFromArea[bestAnchor] = float.PositiveInfinity;
            return false;
        }

        previousPatrolAnchor = bestAnchor;
        return true;
    }

    internal bool TryCheckArea(Vector3 source)
    {
        int area = FindArea(source);
        return area >= 0 && TrySetPath(anchors[area]);
    }

    internal bool TryMoveToSound(Vector3 source) => TryMoveTo(source, out _);

    internal bool TryMoveTo(Vector3 position, out Vector3 destination) =>
        TryCalculatePathTo(position, out destination) && agent.SetPath(path);

    internal bool TryMeasurePathTo(Vector3 position, out float distance)
    {
        distance = 0f;
        if (!TryCalculatePathTo(position, out _))
            return false;

        distance = MeasurePath(path.corners);
        return true;
    }

    private bool TryCalculatePathTo(Vector3 position, out Vector3 destination) =>
        geometry.TryProject(position, filter, out destination) && CalculatePath(destination);

    internal bool TryWarpOffscreen(
        Camera camera,
        Vector3 playerPosition,
        Vector3 playerForward,
        float safeDistance,
        float maximumDistance
    )
    {
        GeometryUtility.CalculateFrustumPlanes(camera, cameraFrustum);
        Vector3 start = agent.nextPosition;
        if (IsInView(start))
            return false;

        Vector3 previousSide = (start - playerPosition).normalized;
        Vector3 destination = start;
        float totalWeight = 0f;
        foreach (Vector3 anchor in anchors)
        {
            float straightDistance = (anchor - start).sqrMagnitude;
            Vector3 offset = anchor - playerPosition;
            if (
                straightDistance < MinimumPatrolLeg * MinimumPatrolLeg
                || straightDistance > maximumDistance * maximumDistance
                || offset.sqrMagnitude < safeDistance * safeDistance
                || IsInView(anchor)
                || MeasureDistance(start, anchor) > maximumDistance
            )
                continue;

            // Впереди и по бокам больше вес у точек, меняющих сторону подхода.
            Vector3 side = offset.normalized;
            float weight = Vector3.Dot(playerForward, side) >= -0.25f ? 2f : 1f;
            if (Vector3.Dot(previousSide, side) < 0.3f)
                weight *= 2f;
            totalWeight += weight;
            if (Random.value * totalWeight <= weight)
                destination = anchor;
        }

        return totalWeight > 0f && agent.Warp(destination);
    }

    private bool IsInView(Vector3 position)
    {
        Vector3 center = position + Vector3.up * (agent.height * 0.5f);
        float diameter = agent.radius * 2f;
        var bounds = new Bounds(center, new Vector3(diameter, agent.height, diameter));
        return GeometryUtility.TestPlanesAABB(cameraFrustum, bounds);
    }

    internal bool CanReachPlayer(Vector3 position) =>
        geometry.IsClear(agent.nextPosition, position)
        && geometry.TryProject(position, filter, out Vector3 projected)
        && CalculatePath(projected);

    internal bool TryCheckLastHeardArea(Vector3 source)
    {
        checkedArea = FindArea(source);
        if (checkedArea < 0 || !TrySetPath(anchors[checkedArea]))
            return false;

        RememberArrivalHeading();
        return true;
    }

    internal bool HasReachedLastHeardArea() =>
        Vector3.Distance(agent.nextPosition, anchors[checkedArea]) <= agent.stoppingDistance + 0.2f;

    internal bool TryChooseRetreatTarget(float budget, out float length)
    {
        Vector3 start = agent.nextPosition;
        Vector3 origin = anchors[checkedArea];
        float currentDistance = MeasureDistance(origin, start);
        float bestScore = float.PositiveInfinity;
        int bestAnchor = -1;
        length = 0f;

        for (int i = 0; i < anchors.Count; i++)
        {
            Vector3 destination = anchors[i];
            float straightDistance = Vector3.Distance(start, destination);
            if (
                straightDistance < MinimumPatrolLeg
                || straightDistance > budget
                || straightDistance >= bestScore
                || !CalculatePath(destination)
            )
                continue;

            Vector3[] corners = path.corners;
            float legLength = MeasurePath(corners);
            if (corners.Length < 2 || legLength > budget)
                continue;

            // Направление первого отрезка учитывает реальный выход из комнаты.
            Vector3 departure = (corners[1] - corners[0]).normalized;
            float direction = Vector3.Dot(retreatHeading, departure);
            float score = legLength + RetreatBacktrackPenalty * (1f - direction);
            if (score >= bestScore)
                continue;

            float distanceFromOrigin = MeasureDistance(origin, destination);
            if (
                float.IsPositiveInfinity(distanceFromOrigin)
                || distanceFromOrigin <= currentDistance + 1f
            )
                continue;

            bestAnchor = i;
            bestScore = score;
            length = legLength;
        }

        if (bestAnchor < 0 || !TrySetPath(anchors[bestAnchor]))
            return false;

        RememberArrivalHeading();
        return true;
    }

    private void RememberArrivalHeading()
    {
        Vector3[] corners = path.corners;
        retreatHeading =
            corners.Length >= 2 ? (corners[^1] - corners[^2]).normalized : agent.transform.forward;
    }

    private int FindArea(Vector3 position)
    {
        if (!geometry.TryProject(position, filter, out Vector3 start))
            return -1;

        int nearest = -1;
        float nearestStraightDistance = float.PositiveInfinity;
        for (int i = 0; i < anchors.Count; i++)
        {
            float distance = (anchors[i] - start).sqrMagnitude;
            if (distance < nearestStraightDistance)
            {
                nearest = i;
                nearestStraightDistance = distance;
            }
        }

        if (nearest < 0)
            return -1;

        float bestDistance = MeasureDistance(start, anchors[nearest]);
        if (bestDistance * bestDistance <= nearestStraightDistance + 0.001f)
            return nearest;

        int bestArea = float.IsPositiveInfinity(bestDistance) ? -1 : nearest;
        for (int i = 0; i < anchors.Count; i++)
        {
            if (i == nearest || (anchors[i] - start).sqrMagnitude >= bestDistance * bestDistance)
                continue;

            float distance = MeasureDistance(start, anchors[i]);
            if (distance < bestDistance)
            {
                bestArea = i;
                bestDistance = distance;
            }
        }

        return bestArea;
    }

    private float MeasureDistance(Vector3 start, Vector3 end)
    {
        if (!NavMesh.Raycast(start, end, out _, filter))
            return Vector3.Distance(start, end);
        if (
            !NavMesh.CalculatePath(start, end, filter, path)
            || path.status != NavMeshPathStatus.PathComplete
        )
            return float.PositiveInfinity;

        return MeasurePath(path.corners);
    }

    private static float MeasurePath(Vector3[] corners)
    {
        float distance = 0f;
        for (int i = 1; i < corners.Length; i++)
            distance += Vector3.Distance(corners[i - 1], corners[i]);
        return distance;
    }

    private bool CalculatePath(Vector3 destination) =>
        agent.CalculatePath(destination, path) && path.status == NavMeshPathStatus.PathComplete;

    private bool TrySetPath(Vector3 destination) =>
        CalculatePath(destination) && agent.SetPath(path);
}
