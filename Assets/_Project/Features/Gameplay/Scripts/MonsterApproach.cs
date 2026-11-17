using System.Collections.Generic;
using UnityEngine;

/// <summary>Ведёт монстра к области дыхания и удерживает его поблизости от неё.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterHearing), typeof(MazeRouteFollower))]
public sealed class MonsterApproach : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float approachRadius = 3f;

    private MonsterHearing hearing;
    private MazeRouteFollower follower;
    private MazeArea lastHeardArea;
    private MazeArea plannedFrom;
    private MazeArea plannedFor;
    private MazeArea previousPatrolArea;
    private bool movementSuspended;

    /// <summary>Приостанавливает выбор точек, сохраняя память о дыхании.</summary>
    internal void SetMovementSuspended(bool suspended)
    {
        movementSuspended = suspended;
        if (suspended)
            ResetPlan();
    }

    private void Awake()
    {
        hearing = GetComponent<MonsterHearing>();
        follower = GetComponent<MazeRouteFollower>();
    }

    private void OnEnable()
    {
        hearing.NoiseHeard += RememberBreathing;
    }

    private void OnDisable()
    {
        hearing.NoiseHeard -= RememberBreathing;
        if (!movementSuspended)
            follower.ClearDestination();

        ResetPlan();
    }

    private void ResetPlan()
    {
        plannedFrom = null;
        plannedFor = null;
        previousPatrolArea = null;
    }

    private void RememberBreathing(MazeNoise noise)
    {
        if (noise.Kind == MazeNoiseKind.Breathing)
            lastHeardArea = noise.Area;
    }

    private void Update()
    {
        MazeLayout layout = hearing.Layout;
        if (movementSuspended || layout == null || lastHeardArea == null)
            return;

        MazeArea current = layout.FindArea(transform.position);
        // На границе прохода сохраняем цель, чтобы сперва дойти до опорной точки.
        if (
            lastHeardArea == plannedFor
            && !follower.HasArrived
            && (current == plannedFrom || follower.HasRoute)
        )
            return;

        plannedFrom = current;
        plannedFor = lastHeardArea;
        MazeArea destination = null;
        if (layout.TryFindRoute(current, lastHeardArea, out var route, out float distance))
        {
            if (distance > approachRadius)
            {
                destination = FindFirstAreaInRadius(current, route, distance);
                previousPatrolArea = null;
            }
            else
            {
                destination = FindPatrolArea(layout, current);
                previousPatrolArea = current;
            }
        }

        if (destination == null)
            follower.ClearDestination();
        else
            follower.SetDestination(destination.Waypoint);
    }

    private MazeArea FindFirstAreaInRadius(
        MazeArea current,
        IReadOnlyList<MazePassage> route,
        float distance
    )
    {
        foreach (MazePassage passage in route)
        {
            current = passage.GetOtherArea(current);
            distance -= passage.Weight;
            if (distance <= approachRadius)
                break;
        }

        return current;
    }

    private MazeArea FindPatrolArea(MazeLayout layout, MazeArea current)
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
                || !layout.TryFindRoute(neighbor, lastHeardArea, out _, out float distance)
                || distance > approachRadius
            )
                continue;

            // По возможности остаёмся в соседних с игроком областях и меняем участок обхода.
            int priority =
                (neighbor == lastHeardArea ? 0 : 2) + (neighbor == previousPatrolArea ? 0 : 1);
            if (priority > bestPriority)
            {
                bestArea = neighbor;
                bestPriority = priority;
            }
        }

        return bestArea;
    }
}
