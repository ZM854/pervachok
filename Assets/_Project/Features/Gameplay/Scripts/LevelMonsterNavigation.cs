using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Находит области по NavMesh и выбирает достижимые цели монстра.</summary>
internal sealed class LevelMonsterNavigation
{
    private const int AreaQueriesPerFrame = 4;
    private const float MinimumPatrolLeg = 2f;
    private const float RetreatBacktrackPenalty = 12f;
    private const float RelocationMinimumRangeFraction = 0.85f;
    private const float RelocationMinimumDirectDistance = 8f;
    private const float RelocationForwardWeight = 3f;

    private readonly NavMeshAgent agent;
    private readonly LevelNavigationQueries geometry;
    private readonly MonsterRoomArea[] rooms;
    private readonly NavMeshQueryFilter filter;
    private readonly List<Vector3> anchors = new();
    private readonly float[] distancesFromArea;
    private readonly NavMeshPath path = new();
    private readonly Renderer[] renderers;
    private readonly Plane[] relocationFrustum = new Plane[6];

    private int playerArea = -1;
    private int preparedCount;
    private int previousPatrolAnchor = -1;
    private int checkedArea;
    private Vector3 retreatHeading;
    private Vector3 retreatLegStart;

    internal LevelMonsterNavigation(NavMeshAgent agent, Transform environment)
    {
        this.agent = agent;
        geometry = new LevelNavigationQueries(environment);
        rooms = environment.GetComponentsInChildren<MonsterRoomArea>();
        renderers = agent.GetComponentsInChildren<Renderer>(true);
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

    internal bool TryChooseRetreatTarget(float budget, Vector3 playerPosition, out float length)
    {
        Vector3 start = agent.nextPosition;
        retreatLegStart = start;
        float currentDistance = HorizontalDistance(playerPosition, start);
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
                || !CalculatePath(destination)
            )
                continue;

            Vector3[] corners = path.corners;
            float legLength = MeasurePath(corners);
            if (
                corners.Length < 2
                || legLength > budget
                || !RetreatPathMovesAway(corners, playerPosition)
                || HorizontalDistance(playerPosition, destination) <= currentDistance + 1f
            )
                continue;

            // Направление первого отрезка учитывает реальный выход из комнаты.
            Vector3 departure = (corners[1] - corners[0]).normalized;
            float direction = Vector3.Dot(retreatHeading, departure);
            float score =
                Mathf.Abs(legLength - Mathf.Min(32f, budget))
                + RetreatBacktrackPenalty * (1f - direction);
            if (score >= bestScore)
                continue;

            bestAnchor = i;
            bestScore = score;
            length = legLength;
        }

        if (bestAnchor < 0)
            return TryChooseLocalRetreatTarget(budget, playerPosition, out length);

        if (!TrySetPath(anchors[bestAnchor]))
            return false;

        RememberArrivalHeading();
        return true;
    }

    /// <summary>Проверяет оставшийся маршрут, если игрок переместился во время отхода.</summary>
    internal bool IsRetreatPathMovingAway(Vector3 playerPosition)
    {
        if (agent.pathPending || !agent.hasPath)
            return true;

        return agent.pathStatus == NavMeshPathStatus.PathComplete
            && RetreatPathMovesAway(agent.path.corners, playerPosition);
    }

    private bool RetreatPathMovesAway(Vector3[] corners, Vector3 playerPosition)
    {
        // Поворот может временно сократить дистанцию, но маршрут не должен вести
        // ближе к котёнку, чем начало отрезка отхода или текущее положение монстра.
        const float tolerance = 0.1f;
        float minimumDistance = Mathf.Min(
            HorizontalDistance(retreatLegStart, playerPosition),
            HorizontalDistance(agent.nextPosition, playerPosition)
        );
        Vector3 start = agent.nextPosition;
        start.y = 0f;
        playerPosition.y = 0f;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 end = corners[i];
            end.y = 0f;
            Vector3 segment = end - start;
            if (segment.sqrMagnitude > 0.0001f)
            {
                float fraction = Mathf.Clamp01(
                    Vector3.Dot(playerPosition - start, segment) / segment.sqrMagnitude
                );
                Vector3 closest = start + segment * fraction;
                if (Vector3.Distance(closest, playerPosition) + tolerance < minimumDistance)
                    return false;
            }
            start = end;
        }
        return true;
    }

    private static float HorizontalDistance(Vector3 first, Vector3 second)
    {
        first.y = second.y;
        return Vector3.Distance(first, second);
    }

    private bool TryChooseLocalRetreatTarget(float budget, Vector3 playerPosition, out float length)
    {
        // Опоры могут находиться за поворотом обратно к игроку. Ищем короткий отход
        // в свободном направлении, сохраняя запрет на приближение к котёнку.
        Vector3 start = agent.nextPosition;
        Vector3 away = start - playerPosition;
        away.y = 0f;
        away = away.sqrMagnitude > 0.001f ? away.normalized : retreatHeading;
        float currentDistance = HorizontalDistance(start, playerPosition);
        float bestGain = 0f;
        Vector3 bestPosition = default;
        length = 0f;
        for (int angle = -90; angle <= 90; angle += 15)
        {
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * away;
            Vector3 destination = start + direction * Mathf.Min(12f, budget);
            if (NavMesh.Raycast(start, destination, out NavMeshHit hit, filter))
                destination = hit.position - direction * 0.2f;

            if (
                !geometry.TryProject(destination, filter, out destination)
                || !CalculatePath(destination)
            )
                continue;

            Vector3[] corners = path.corners;
            float routeLength = MeasurePath(corners);
            float gain = HorizontalDistance(destination, playerPosition) - currentDistance;
            if (
                gain <= Mathf.Max(0.5f, bestGain)
                || routeLength < 0.5f
                || routeLength > budget
                || !RetreatPathMovesAway(corners, playerPosition)
            )
                continue;

            bestGain = gain;
            bestPosition = destination;
            length = routeLength;
        }

        if (bestGain == 0f || !TrySetPath(bestPosition))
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

    internal bool TryRunPast(Vector3 lastHeardPosition, float distance)
    {
        Vector3 direction = lastHeardPosition - agent.nextPosition;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            direction = agent.transform.forward;

        Vector3 requested = lastHeardPosition + direction.normalized * distance;

        if (
            !geometry.TryProject(requested, filter, out Vector3 destination)
            || NavMesh.Raycast(agent.nextPosition, destination, out _, filter)
            || !geometry.IsClear(agent.nextPosition, destination)
        )
        {
            return false;
        }

        return TrySetPath(destination);
    }

    internal bool PrepareRetreatFrom(Vector3 position)
    {
        int area = FindArea(position);
        if (area < 0)
            return false;

        checkedArea = area;
        retreatHeading = agent.nextPosition - position;
        retreatHeading.y = 0f;
        retreatHeading =
            retreatHeading.sqrMagnitude > 0.001f
                ? retreatHeading.normalized
                : -agent.transform.forward;
        return true;
    }

    internal bool TryRelocate(
        Vector3 playerPosition,
        Vector3 playerVelocity,
        Camera camera,
        NavMeshMonsterHearing hearing
    )
    {
        float maximumDistance = hearing.SprintingRange;
        if (!(maximumDistance > 0f) || float.IsInfinity(maximumDistance))
            return false;

        GeometryUtility.CalculateFrustumPlanes(camera, relocationFrustum);
        Bounds body = GetBodyBounds();
        if (GeometryUtility.TestPlanesAABB(relocationFrustum, body))
            return false;

        Vector3 origin = agent.nextPosition;
        float currentDistance = hearing.MeasureAcousticDistance(origin, playerPosition, out _);
        if (!(currentDistance > maximumDistance) || float.IsInfinity(currentDistance))
            return false;

        float minimumDistance = maximumDistance * RelocationMinimumRangeFraction;
        playerVelocity.y = 0f;
        Vector3 playerHeading = playerVelocity.normalized;
        float totalWeight = 0f;
        Vector3 destination = default;
        foreach (MonsterRoomArea room in rooms)
        {
            if (room == null || !room.isActiveAndEnabled || room.Contains(playerPosition))
                continue;

            foreach (Transform spawn in room.SpawnPoints)
            {
                if (
                    spawn == null
                    || !spawn.gameObject.activeInHierarchy
                    || !geometry.TryProject(spawn.position, filter, out Vector3 point)
                    || !room.Contains(point)
                    || !CanRelocateTo(point, playerPosition, origin, maximumDistance, body)
                )
                    continue;

                float distance = hearing.MeasureAcousticDistance(
                    point,
                    playerPosition,
                    out Vector3 departure
                );
                if (distance < minimumDistance || distance > maximumDistance)
                    continue;

                // Первый отрезок маршрута от игрока учитывает развилки и стены.
                departure.y = 0f;
                float weight =
                    Vector3.Dot(playerHeading, departure.normalized) > 0.5f
                        ? RelocationForwardWeight
                        : 1f;
                totalWeight += weight;
                if (Random.value * totalWeight <= weight)
                    destination = point;
            }
        }

        if (totalWeight <= 0f || !agent.Warp(destination))
            return false;

        hearing.InvalidatePathCache();
        return true;
    }

    private Bounds GetBodyBounds()
    {
        var bounds = new Bounds(
            agent.nextPosition + Vector3.up * (agent.height * 0.5f),
            new Vector3(agent.radius * 2f, agent.height, agent.radius * 2f)
        );
        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
                bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    private bool CanRelocateTo(
        Vector3 point,
        Vector3 playerPosition,
        Vector3 origin,
        float maximumDistance,
        Bounds body
    )
    {
        float directDistance = Vector3.Distance(playerPosition, point);
        if (directDistance < RelocationMinimumDirectDistance || directDistance > maximumDistance)
            return false;

        body.center += point - origin;
        if (GeometryUtility.TestPlanesAABB(relocationFrustum, body))
            return false;

        // Проверяем объём агента у пола, где одной проекции на NavMesh недостаточно.
        float radius = agent.radius;
        Vector3 bottom = point + Vector3.up * (radius + 0.05f);
        Vector3 top = point + Vector3.up * Mathf.Max(radius + 0.05f, agent.height - radius);
        return !Physics.CheckCapsule(
            bottom,
            top,
            radius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
    }

    /// <summary>Выбирает точку перед источником, не давая монстру заходить внутрь капсулы игрока.</summary>
    internal bool TryApproachAtDistance(Vector3 source, float distance, out Vector3 destination)
    {
        destination = default;
        if (!TryCalculatePathTo(source, out Vector3 target))
            return false;

        Vector3[] corners = path.corners;
        float remaining = distance;
        Vector3 requested = agent.nextPosition;
        bool found = false;
        for (int i = corners.Length - 1; i > 0; i--)
        {
            float length = Vector3.Distance(corners[i], corners[i - 1]);
            if (length >= remaining)
            {
                requested = Vector3.MoveTowards(corners[i], corners[i - 1], remaining);
                found = true;
                break;
            }
            remaining -= length;
        }
        if (!found || Vector3.Distance(requested, target) < distance - 0.1f)
        {
            Vector3 away = agent.nextPosition - target;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f)
                away = -agent.transform.forward;
            requested = target + away.normalized * distance;
        }
        if (
            !geometry.TryProject(requested, filter, out destination)
            || Vector3.Distance(destination, target) < distance - 0.2f
        )
            return false;
        return TrySetPath(destination);
    }
}
