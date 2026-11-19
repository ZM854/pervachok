using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Строит кратчайший проходимый путь между точками на полу лабиринта.</summary>
internal sealed class MazeNavigationPlanner
{
    private const float ContactTolerance = 0.002f;
    internal const float CrossingTolerance = 0.0001f;

    internal readonly struct Waypoint
    {
        internal Vector3 Position { get; }
        internal MazePassage Passage { get; }
        private MazeArea EntryArea { get; }

        internal Waypoint(Vector3 position, MazePassage passage = null, MazeArea entryArea = null)
        {
            Position = position;
            Passage = passage;
            EntryArea = entryArea;
        }

        internal bool IsAcross(Vector3 position) =>
            Passage.GetSignedDistance(EntryArea, position) > CrossingTolerance;
    }

    private readonly struct Node
    {
        internal Waypoint Point { get; }
        private MazeArea First { get; }
        private MazeArea Second { get; }

        internal Node(Waypoint point, MazeArea first, MazeArea second = null)
        {
            Point = point;
            First = first;
            Second = second;
        }

        internal MazeArea SharedArea(Node other)
        {
            if (First == other.First || First == other.Second)
                return First;
            return Second == other.First || Second == other.Second ? Second : null;
        }
    }

    private const int StartIndex = 0;
    private const int GoalIndex = 1;

    private readonly MazeLayout layout;
    private readonly CharacterController controller;
    private readonly List<Node> nodes = new();
    private readonly Collider[] overlaps = new Collider[8];
    private readonly RaycastHit[] hits = new RaycastHit[8];

    internal MazeNavigationPlanner(MazeLayout layout, CharacterController controller)
    {
        this.layout = layout;
        this.controller = controller;
    }

    // Игрок может стоять ближе к стене, чем позволяет более широкая капсула монстра.
    internal bool TryGetReachableGoal(Vector3 position, MazeArea area, out Vector3 goal)
    {
        goal = position;
        if (area == null)
            return false;
        if (IsSegmentClear(position, position))
            return true;

        Vector3 inward = area.Waypoint - position;
        inward.y = 0f;
        float maximumOffset = Mathf.Min(controller.radius, inward.magnitude);
        if (maximumOffset <= 0f)
            return false;

        const int samples = 4;
        Vector3 direction = inward.normalized;
        for (int i = 1; i <= samples; i++)
        {
            Vector3 candidate = position + direction * (maximumOffset * i / samples);
            if (!IsSegmentClear(candidate, candidate))
                continue;

            Vector3 center = candidate + controller.transform.TransformVector(controller.center);
            Vector3 offset = position - candidate;
            foreach (
                RaycastHit hit in Physics.RaycastAll(
                    center,
                    offset.normalized,
                    offset.magnitude,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (IsObstacle(hit.collider))
                    return false;
            }

            goal = candidate;
            return true;
        }

        return false;
    }

    internal bool TryBuildRoute(
        Vector3 start,
        MazeArea startArea,
        Vector3 goal,
        MazeArea goalArea,
        List<Waypoint> route
    )
    {
        route.Clear();
        if (startArea == null || goalArea == null)
            return false;

        if (startArea == goalArea && IsSegmentClear(start, goal))
        {
            route.Add(new Waypoint(goal));
            return true;
        }

        nodes.Clear();
        nodes.Add(new Node(new Waypoint(start), startArea));
        nodes.Add(new Node(new Waypoint(goal), goalArea));
        var areas = new HashSet<MazeArea>(layout.Areas);
        foreach (MazePassage passage in layout.Passages)
        {
            if (
                passage?.Point != null
                && passage.First != null
                && passage.Second != null
                && passage.First != passage.Second
                && areas.Contains(passage.First)
                && areas.Contains(passage.Second)
            )
                nodes.Add(
                    new Node(
                        new Waypoint(passage.Point.position, passage),
                        passage.First,
                        passage.Second
                    )
                );
        }

        foreach (MazeArea area in layout.Areas)
        {
            if (area != null)
                nodes.Add(new Node(new Waypoint(area.Waypoint), area));
        }

        var distances = new float[nodes.Count];
        Array.Fill(distances, float.PositiveInfinity);
        distances[StartIndex] = 0f;
        var settled = new bool[nodes.Count];
        var previous = new int[nodes.Count];
        var segmentAreas = new MazeArea[nodes.Count];

        // Проём принадлежит обеим областям. Рёбра внутри области проверяются размером капсулы.
        for (int current = StartIndex; current != GoalIndex; )
        {
            settled[current] = true;
            Node from = nodes[current];
            int closest = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (settled[i])
                    continue;

                Node to = nodes[i];
                MazeArea shared = from.SharedArea(to);
                if (shared != null)
                {
                    Vector3 step = to.Point.Position - from.Point.Position;
                    step.y = 0f;
                    float candidate = distances[current] + step.magnitude;
                    if (
                        candidate < distances[i]
                        && IsSegmentClear(from.Point.Position, to.Point.Position)
                    )
                    {
                        distances[i] = candidate;
                        previous[i] = current;
                        segmentAreas[i] = shared;
                    }
                }

                if (
                    !float.IsPositiveInfinity(distances[i])
                    && (closest < 0 || distances[i] < distances[closest])
                )
                    closest = i;
            }

            if (closest < 0)
                return false;

            current = closest;
        }

        MazeArea outgoingArea = null;
        for (int i = GoalIndex; i != StartIndex; i = previous[i])
        {
            Waypoint point = nodes[i].Point;
            MazeArea incomingArea = segmentAreas[i];
            var crossing = new Waypoint(point.Position, point.Passage, incomingArea);
            // У центра проёма можно повернуть внутри одной области или закончить путь на границе.
            if (
                point.Passage != null
                && incomingArea != outgoingArea
                && crossing.IsAcross(route[^1].Position)
            )
                route.Add(crossing);
            else
                route.Add(new Waypoint(point.Position));
            outgoingArea = incomingArea;
        }
        route.Reverse();
        return true;
    }

    internal bool IsSegmentClear(Vector3 from, Vector3 to)
    {
        Transform actor = controller.transform;
        Vector3 scale = actor.lossyScale;
        // Move учитывает контактный зазор капсулы при подходе к стене.
        float clearance =
            controller.radius + Mathf.Max(0f, controller.skinWidth - ContactTolerance);
        float radius = clearance * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float shaft = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * 0.5f - radius);
        Vector3 center = from + actor.TransformVector(controller.center);
        Vector3 bottom = center - Vector3.up * shaft;
        Vector3 top = center + Vector3.up * shaft;

        // Cast не учитывает коллайдеры, которые уже пересекают капсулу в начальной точке.
        const int layers = Physics.DefaultRaycastLayers;
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
        Collider[] overlapping = overlaps;
        int overlapCount = Physics.OverlapCapsuleNonAlloc(
            bottom,
            top,
            radius,
            overlapping,
            layers,
            triggers
        );
        if (overlapCount == overlapping.Length)
        {
            overlapping = Physics.OverlapCapsule(bottom, top, radius, layers, triggers);
            overlapCount = overlapping.Length;
        }

        for (int i = 0; i < overlapCount; i++)
        {
            if (IsObstacle(overlapping[i]))
                return false;
        }

        Vector3 offset = to - from;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance <= Mathf.Epsilon)
            return true;

        Vector3 direction = offset / distance;
        RaycastHit[] obstructions = hits;
        int hitCount = Physics.CapsuleCastNonAlloc(
            bottom,
            top,
            radius,
            direction,
            obstructions,
            distance,
            layers,
            triggers
        );
        if (hitCount == obstructions.Length)
        {
            obstructions = Physics.CapsuleCastAll(
                bottom,
                top,
                radius,
                direction,
                distance,
                layers,
                triggers
            );
            hitCount = obstructions.Length;
        }

        for (int i = 0; i < hitCount; i++)
        {
            if (IsObstacle(obstructions[i].collider))
                return false;
        }

        return true;
    }

    private bool IsObstacle(Collider collider) =>
        collider != null
        && collider is not CharacterController
        && !collider.transform.IsChildOf(controller.transform);
}
