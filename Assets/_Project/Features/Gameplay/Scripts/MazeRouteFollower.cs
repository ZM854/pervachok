using System.Collections.Generic;
using UnityEngine;

/// <summary>Ведёт объект по опорным точкам областей и проходам лабиринта.</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class MazeRouteFollower : MonoBehaviour
{
    private const float ArrivalDistance = 0.015f;

    [SerializeField]
    private MazeLayout layout;

    [SerializeField, Min(0f)]
    private float speed = 3.5f;

    private readonly List<Vector3> waypoints = new();
    private CharacterController controller;
    private MazeArea routeArea;
    private MazeArea routeTargetArea;
    private int nextWaypoint;
    private Vector3 destination;
    private bool hasDestination;
    private bool passStartingWaypoint;
    private float? speedOverride;

    /// <summary>Показывает, связан ли графом текущий участок с областью цели.</summary>
    public bool HasRoute { get; private set; }

    /// <summary>Показывает, достигнута ли конечная точка после прохождения маршрута.</summary>
    public bool HasArrived
    {
        get
        {
            if (!HasRoute || nextWaypoint < waypoints.Count)
                return false;

            Vector3 offset = destination - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= ArrivalDistance * ArrivalDistance;
        }
    }

    /// <summary>Задаёт мировую позицию цели. Движение происходит по горизонтальной плоскости.</summary>
    public void SetDestination(Vector3 position)
    {
        SetDestination(position, passStartingWaypoint: true);
    }

    /// <summary>Продолжает движение к опорной точке или через проход впереди.</summary>
    internal void ContinueForward()
    {
        MazeArea current = layout.FindArea(transform.position);
        if (current == null)
        {
            ClearDestination();
            return;
        }

        Vector3 next = current.Waypoint;
        float bestAlignment = Mathf.Max(0f, GetForwardAlignment(next));
        foreach (MazePassage passage in layout.Passages)
        {
            if (passage == null || !passage.IsTraversable)
                continue;

            MazeArea neighbor = passage.GetOtherArea(current);
            if (neighbor == null || neighbor == current)
                continue;

            Vector3 entrance = passage.Point.position;
            float alignment = GetForwardAlignment(entrance);
            if ((entrance - transform.position).sqrMagnitude <= ArrivalDistance * ArrivalDistance)
                alignment = GetForwardAlignment(neighbor.Waypoint);

            // Путь к соседней точке должен действительно начинаться с выбранного прохода.
            if (
                alignment <= bestAlignment
                || !layout.TryFindRoute(current, neighbor, out var route, out _)
                || route.Count != 1
                || route[0] != passage
            )
                continue;

            next = neighbor.Waypoint;
            bestAlignment = alignment;
        }

        if (bestAlignment > 0f)
            SetDestination(next, passStartingWaypoint: false);
        else
            ClearDestination();
    }

    private void SetDestination(Vector3 position, bool passStartingWaypoint)
    {
        destination = position;
        hasDestination = true;
        this.passStartingWaypoint = passStartingWaypoint;
    }

    private float GetForwardAlignment(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude > ArrivalDistance * ArrivalDistance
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
    }

    private void OnDisable()
    {
        ResetRoute();
    }

    private void Update()
    {
        if (!hasDestination || layout == null)
            return;

        MazeArea current = layout.FindArea(transform.position);
        MazeArea target = layout.FindArea(destination);
        if (current != routeArea || target != routeTargetArea)
            RebuildRoute(current, target);

        if (HasRoute)
            Advance((speedOverride ?? speed) * Time.deltaTime);
    }

    private void RebuildRoute(MazeArea current, MazeArea target)
    {
        bool enteredArea =
            routeArea != null
            && current != routeArea
            && (passStartingWaypoint || target == routeTargetArea);
        routeArea = current;
        routeTargetArea = target;
        waypoints.Clear();
        nextWaypoint = 0;
        HasRoute = layout.TryFindRoute(current, target, out var passages, out _);
        if (!HasRoute)
            return;

        // После смены области доводим объект от прохода до её опорной точки.
        if (enteredArea || (passStartingWaypoint && passages.Count > 0))
            waypoints.Add(current.Waypoint);

        foreach (MazePassage passage in passages)
        {
            waypoints.Add(passage.Point.position);
            current = passage.GetOtherArea(current);
            waypoints.Add(current.Waypoint);
        }
    }

    private void Advance(float availableDistance)
    {
        while (availableDistance > 0f)
        {
            bool followingWaypoints = nextWaypoint < waypoints.Count;
            Vector3 target = followingWaypoints ? waypoints[nextWaypoint] : destination;
            Vector3 offset = target - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance <= ArrivalDistance)
            {
                if (!followingWaypoints)
                    return;

                nextWaypoint++;
                continue;
            }

            float step = Mathf.Min(distance, availableDistance);
            Vector3 direction = offset / distance;
            transform.forward = direction;
            controller.Move(direction * step);
            availableDistance -= step;

            // При столкновении ждём следующий кадр вместо повторных попыток в этом же кадре.
            offset = target - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > ArrivalDistance * ArrivalDistance)
                return;
        }
    }

    private void ResetRoute()
    {
        routeArea = null;
        routeTargetArea = null;
        HasRoute = false;
        waypoints.Clear();
        nextWaypoint = 0;
    }
}
