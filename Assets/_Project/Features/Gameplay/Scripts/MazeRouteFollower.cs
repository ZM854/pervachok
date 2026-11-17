using System.Collections.Generic;
using UnityEngine;

/// <summary>Ведёт капсулу монстра по проверенным участкам между проёмами лабиринта.</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class MazeRouteFollower : MonoBehaviour
{
    private const float ArrivalDistance = 0.015f;
    private const float DoorwayArrivalDistance = 0.001f;
    private const float BlockedRouteRetryDelay = 0.2f;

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
    private int nextWaypoint;
    private Vector3 destination;
    private bool hasDestination;
    private float retryAt;
    private float? speedOverride;

    /// <summary>Показывает, построен ли физически проходимый путь к цели.</summary>
    public bool HasRoute => route.Count > 0;

    /// <summary>Показывает, достигнута ли конечная точка пути.</summary>
    public bool HasArrived => HasRoute && nextWaypoint == route.Count;

    /// <summary>Задаёт мировую позицию цели. Движение происходит по горизонтальной плоскости.</summary>
    public void SetDestination(Vector3 position)
    {
        destination = position;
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
        float bestAlignment = Mathf.Max(0f, GetForwardAlignment(next));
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
        plannedGoal = next;
        plannedGoalArea = goalArea;
        if (nextPassage != null)
            route.Add(new MazeNavigationPlanner.Waypoint(nextPassage.Point.position, nextPassage));
        route.Add(new MazeNavigationPlanner.Waypoint(next));
    }

    private float GetForwardAlignment(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude > DoorwayArrivalDistance * DoorwayArrivalDistance
            ? Vector3.Dot(transform.forward, offset.normalized)
            : 0f;
    }

    /// <summary>Сбрасывает цель и останавливает движение.</summary>
    public void ClearDestination()
    {
        hasDestination = false;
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
    }

    private void Update()
    {
        if (!hasDestination || layout == null)
            return;

        planner ??= new MazeNavigationPlanner(layout, controller);
        Vector3 position = transform.position;
        bool movedExternally = position != lastPosition;
        if (movedExternally || !HasRoute || destination != plannedGoal)
            UpdateRoute(position, movedExternally);

        if (HasRoute)
            Advance((speedOverride ?? speed) * Time.deltaTime);

        lastPosition = transform.position;
    }

    private void UpdateRoute(Vector3 position, bool movedExternally)
    {
        MazeArea goalArea = layout.FindArea(destination);
        bool canReuseRoute = !movedExternally && goalArea == plannedGoalArea;
        if (canReuseRoute && !HasRoute && Time.time < retryAt)
            return;

        if (!planner.TryGetReachableGoal(destination, goalArea, out Vector3 goal))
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
        plannedGoal = destination;
        plannedGoalArea = goalArea;
        if (!planner.TryBuildRoute(position, layout.FindArea(position), goal, goalArea, route))
            retryAt = Time.time + BlockedRouteRetryDelay;
    }

    private void Advance(float availableDistance)
    {
        while (nextWaypoint < route.Count && availableDistance > 0f)
        {
            var point = route[nextWaypoint];
            float tolerance = point.Passage != null ? DoorwayArrivalDistance : ArrivalDistance;
            Vector3 before = transform.position;
            Vector3 offset = point.Position - before;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance <= tolerance)
            {
                nextWaypoint++;
                continue;
            }

            float step = Mathf.Min(distance, availableDistance);
            CollisionFlags collisions = controller.Move(offset / distance * step);
            availableDistance -= step;

            Vector3 position = transform.position;
            Vector3 movement = position - before;
            movement.y = 0f;
            if (movement.sqrMagnitude > 0.00000001f)
                transform.forward = movement.normalized;

            offset = point.Position - position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= tolerance * tolerance)
            {
                nextWaypoint++;
                continue;
            }

            if (
                (collisions & CollisionFlags.Sides) != 0
                && !planner.IsSegmentClear(position, point.Position)
            )
            {
                ResetRoute();
                retryAt = Time.time + BlockedRouteRetryDelay;
            }

            return;
        }
    }

    private void ResetRoute()
    {
        route.Clear();
        nextWaypoint = 0;
        retryAt = 0f;
    }
}
