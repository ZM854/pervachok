using System.Collections.Generic;
using UnityEngine;

internal enum MazeRouteStatus
{
    Idle,
    Moving,
    Arrived,
    Blocked,
}

/// <summary>Ведёт капсулу монстра по проверенным участкам между проёмами лабиринта.</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class MazeRouteFollower : MonoBehaviour
{
    private const float ArrivalDistance = 0.015f;
    private const float DoorwayArrivalDistance = 0.001f;
    private const float DoorwayGoalInset = 0.005f;
    private const float BlockedRouteRetryDelay = 0.2f;
    private const float StallTimeout = 0.5f;
    private const float MinimumProgressRatio = 0.01f;

    [SerializeField]
    private MazeLayout layout;

    [SerializeField, Min(0f)]
    private float speed = 3.5f;

    private readonly List<MazeNavigationPlanner.Waypoint> route = new();
    private CharacterController controller;
    private MazeNavigationPlanner planner;
    private MazeArea plannedGoalArea;
    private Vector3 plannedGoal;
    private Vector3 lastPosition;
    private Vector3 segmentStart;
    private Vector3 lastCompletedDirection;
    private int nextWaypoint;
    private Vector3 destination;
    private MazeArea destinationArea;
    private bool hasDestination;
    private float retryAt;
    private float stalledTime;
    private float? speedOverride;

    /// <summary>Показывает, построен ли физически проходимый путь к цели.</summary>
    public bool HasRoute => route.Count > 0;

    /// <summary>Показывает, достигнута ли конечная точка пути.</summary>
    public bool HasArrived => HasRoute && nextWaypoint == route.Count;

    /// <summary>Состояние последней команды после планирования и фактического движения капсулы.</summary>
    internal MazeRouteStatus Status =>
        !hasDestination ? MazeRouteStatus.Idle
        : HasArrived ? MazeRouteStatus.Arrived
        : !HasRoute || stalledTime >= StallTimeout ? MazeRouteStatus.Blocked
        : MazeRouteStatus.Moving;

    /// <summary>Задаёт мировую позицию цели. Движение происходит по горизонтальной плоскости.</summary>
    public void SetDestination(Vector3 position)
    {
        SetDestination(position, null);
    }

    /// <summary>Задаёт услышанную позицию и подтверждённую область источника.</summary>
    internal void SetDestination(Vector3 position, MazeArea area)
    {
        destination = position;
        destinationArea = area;
        hasDestination = true;
    }

    /// <summary>Продолжает движение к опорной точке или через проходимый проём впереди.</summary>
    internal void ContinueForward()
    {
        Vector3 position = transform.position;
        MazeArea current = layout.FindArea(position);
        if (current == null)
        {
            ClearDestination();
            return;
        }

        Vector3 next = current.Waypoint;
        MazePassage nextPassage = null;
        MazeArea goalArea = current;
        // Точка, уже достигнутая с допуском прибытия, не должна снова становиться целью пробега.
        float bestAlignment =
            HorizontalOffset(position, next).sqrMagnitude > ArrivalDistance * ArrivalDistance
                ? Mathf.Max(0f, GetForwardAlignment(next))
                : 0f;
        if (bestAlignment > 0f && !planner.IsSegmentClear(position, next))
            bestAlignment = 0f;

        foreach (MazePassage passage in layout.Passages)
        {
            if (passage?.Point == null)
                continue;

            MazeArea neighbor = passage.GetOtherArea(current);
            if (neighbor == null || neighbor == current)
                continue;

            Vector3 entrance = passage.Point.position;
            Vector3 portalOffset = entrance - position;
            portalOffset.y = 0f;
            float alignment = GetForwardAlignment(entrance);
            if (portalOffset.sqrMagnitude <= DoorwayArrivalDistance * DoorwayArrivalDistance)
                alignment = GetForwardAlignment(neighbor.Waypoint);

            if (
                alignment <= bestAlignment
                || !planner.IsSegmentClear(position, entrance)
                || !planner.IsSegmentClear(entrance, neighbor.Waypoint)
            )
                continue;

            next = neighbor.Waypoint;
            nextPassage = passage;
            goalArea = neighbor;
            bestAlignment = alignment;
        }

        if (bestAlignment <= 0f)
        {
            ClearDestination();
            return;
        }

        SetDestination(next);
        ResetRoute();
        segmentStart = position;
        stalledTime = 0f;
        plannedGoal = next;
        plannedGoalArea = goalArea;
        if (nextPassage != null)
            route.Add(
                new MazeNavigationPlanner.Waypoint(nextPassage.Point.position, nextPassage, current)
            );
        route.Add(new MazeNavigationPlanner.Waypoint(next));
    }

    private float GetForwardAlignment(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude > DoorwayArrivalDistance * DoorwayArrivalDistance
            ? Vector3.Dot(lastCompletedDirection, offset.normalized)
            : 0f;
    }

    /// <summary>Сбрасывает цель и останавливает движение.</summary>
    public void ClearDestination()
    {
        hasDestination = false;
        plannedGoalArea = null;
        lastCompletedDirection = Vector3.zero;
        stalledTime = 0f;
        ResetRoute();
    }

    /// <summary>Временно задаёт скорость. Значение null возвращает скорость из Inspector.</summary>
    public void SetSpeedOverride(float? movementSpeed)
    {
        speedOverride = movementSpeed.HasValue ? Mathf.Max(0f, movementSpeed.Value) : null;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        lastPosition = transform.position;
    }

    private void OnDisable()
    {
        ResetRoute();
        lastCompletedDirection = Vector3.zero;
        stalledTime = 0f;
    }

    private void Update()
    {
        if (Time.timeScale == 0f || !hasDestination || layout == null)
            return;

        planner ??= new MazeNavigationPlanner(layout, controller);
        Vector3 position = transform.position;
        bool movedExternally = position != lastPosition;
        if (
            movedExternally
            || !HasRoute
            || destination != plannedGoal
            || (destinationArea != null && destinationArea != plannedGoalArea)
        )
            UpdateRoute(position, movedExternally);

        float distance = (speedOverride ?? speed) * Time.deltaTime;
        if (HasRoute && distance > 0f)
        {
            float progress = Advance(distance);
            stalledTime =
                HasArrived || progress >= distance * MinimumProgressRatio
                    ? 0f
                    : stalledTime + Time.deltaTime;
        }

        lastPosition = transform.position;
    }

    private void UpdateRoute(Vector3 position, bool movedExternally)
    {
        Vector3 target = destination;
        MazeArea geometricArea = layout.FindArea(target);
        MazeArea goalArea = destinationArea ?? layout.FindStableArea(target, plannedGoalArea);
        MazePassage doorway = layout.FindPassage(goalArea, geometricArea, target);
        if (
            doorway != null
            && Mathf.Abs(doorway.GetSignedDistance(goalArea, target))
                <= MazeLayout.DoorwayAreaMargin
        )
        {
            // У порога меняем конец пути внутри подтверждённой области цели.
            float offset = doorway.GetSignedDistance(goalArea, target) + DoorwayGoalInset;
            target -= doorway.GetExitNormal(goalArea) * offset;
        }
        else
        {
            goalArea = geometricArea;
        }

        bool canReuseRoute = !movedExternally && goalArea == plannedGoalArea;
        if (canReuseRoute && !HasRoute && Time.time < retryAt)
            return;

        if (!planner.TryGetReachableGoal(target, goalArea, out Vector3 goal))
        {
            ResetRoute();
            plannedGoalArea = goalArea;
            retryAt = Time.time + BlockedRouteRetryDelay;
            return;
        }

        if (canReuseRoute && HasRoute)
        {
            // Смена конечной точки внутри области сохраняет уже пройденные проёмы.
            int last = route.Count - 1;
            Vector3 from = nextWaypoint < last ? route[last - 1].Position : position;
            if (planner.IsSegmentClear(from, goal))
            {
                route[last] = new MazeNavigationPlanner.Waypoint(goal);
                nextWaypoint = Mathf.Min(nextWaypoint, last);
                plannedGoal = destination;
                return;
            }
        }

        ResetRoute();
        segmentStart = position;
        plannedGoal = destination;
        plannedGoalArea = goalArea;
        if (!planner.TryBuildRoute(position, layout.FindArea(position), goal, goalArea, route))
            retryAt = Time.time + BlockedRouteRetryDelay;
    }

    private float Advance(float availableDistance)
    {
        float progress = 0f;
        while (nextWaypoint < route.Count && availableDistance > 0f)
        {
            var point = route[nextWaypoint];
            Vector3 before = transform.position;
            // После проёма поворот может стать доступным раньше, чем капсула дойдёт до опорной точки.
            if (
                point.Passage == null
                && nextWaypoint + 1 < route.Count
                && planner.IsSegmentClear(before, route[nextWaypoint + 1].Position)
            )
            {
                segmentStart = before;
                nextWaypoint++;
                continue;
            }

            if (ReachedWaypoint(point, before))
            {
                CompleteWaypoint(point);
                continue;
            }

            Vector3 target = point.Position;
            Vector3 offset = HorizontalOffset(before, target);
            bool headingToDoorway =
                point.Passage != null
                && offset.sqrMagnitude > DoorwayArrivalDistance * DoorwayArrivalDistance;
            if (point.Passage != null && !headingToDoorway)
            {
                // На пороге ведём капсулу по следующему участку, пока она не окажется за плоскостью проёма.
                target = route[nextWaypoint + 1].Position;
                offset = HorizontalOffset(before, target);
            }

            float distance = offset.magnitude;
            if (distance <= Mathf.Epsilon)
                return progress;

            float step = Mathf.Min(distance, availableDistance);
            CollisionFlags collisions = controller.Move(offset / distance * step);
            availableDistance -= step;

            Vector3 position = transform.position;
            progress += Mathf.Max(0f, distance - HorizontalOffset(position, target).magnitude);
            Vector3 movement = position - before;
            movement.y = 0f;
            if (movement.sqrMagnitude > 0.00000001f)
                transform.forward = movement.normalized;

            if (ReachedWaypoint(point, position))
            {
                CompleteWaypoint(point);
                continue;
            }

            if (
                headingToDoorway
                && HorizontalOffset(position, point.Position).sqrMagnitude
                    <= DoorwayArrivalDistance * DoorwayArrivalDistance
            )
                continue;

            if (
                (collisions & CollisionFlags.Sides) != 0
                && !planner.IsSegmentClear(position, target)
            )
            {
                ResetRoute();
                retryAt = Time.time + BlockedRouteRetryDelay;
            }

            return progress;
        }

        return progress;
    }

    private void CompleteWaypoint(MazeNavigationPlanner.Waypoint point)
    {
        Vector3 completed = HorizontalOffset(segmentStart, point.Position);
        // Поворот капсулы при скольжении вдоль стены не меняет направление пройденного участка.
        if (completed.sqrMagnitude > ArrivalDistance * ArrivalDistance)
            lastCompletedDirection = completed.normalized;
        segmentStart = point.Position;
        nextWaypoint++;
    }

    private static bool ReachedWaypoint(
        MazeNavigationPlanner.Waypoint waypoint,
        Vector3 position
    ) =>
        waypoint.Passage != null
            ? waypoint.IsAcross(position)
            : HorizontalOffset(position, waypoint.Position).sqrMagnitude
                <= ArrivalDistance * ArrivalDistance;

    private static Vector3 HorizontalOffset(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        return offset;
    }

    private void ResetRoute()
    {
        route.Clear();
        nextWaypoint = 0;
        retryAt = 0f;
    }
}
