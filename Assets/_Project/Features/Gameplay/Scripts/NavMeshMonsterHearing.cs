using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Проверяет слышимость игрового шума по проходимой геометрии уровня.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class NavMeshMonsterHearing : MonoBehaviour
{
    private const float BendAngle = 35f;
    private const float QueryInterval = 0.1f;
    private const float CacheLifetime = 0.2f;
    private const float CacheMovement = 0.5f;

    [SerializeField]
    private PlayerNoiseEmitter playerNoise;

    [SerializeField]
    private Transform environment;

    [SerializeField, Min(0f)]
    private float breathingRange = 10f;

    [SerializeField, Min(0f)]
    private float walkingRange = 28f;

    [SerializeField, Min(0f)]
    private float interactionRange = 37f;

    [SerializeField, Min(0f)]
    private float sprintingRange = 46f;

    [SerializeField, Min(0f)]
    [Tooltip("Дополнительное акустическое расстояние в метрах за заметный изгиб маршрута.")]
    private float bendAttenuation;

    private NavMeshAgent agent;
    private LevelNavigationQueries navigation;
    private NavMeshPath path;
    private Vector3 cachedStart;
    private Vector3 cachedEnd;
    private NavMeshQueryFilter cachedFilter;
    private float cachedDistance;
    private float cacheExpiresAt;
    private float nextQueryTime;

    /// <summary>Передаёт услышанный сигнал и его акустическое расстояние в метрах.</summary>
    public event Action<GameplayNoise, float> NoiseHeard;

    /// <summary>Дальность обычного сигнала бега, который создаёт игрок.</summary>
    internal float SprintingRange => sprintingRange;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        navigation = new LevelNavigationQueries(environment);
        path = new NavMeshPath();
    }

    private void OnEnable()
    {
        if (playerNoise != null)
            playerNoise.GameplayNoiseEmitted += Hear;
    }

    private void OnDisable()
    {
        if (playerNoise != null)
            playerNoise.GameplayNoiseEmitted -= Hear;

        InvalidatePathCache();
    }

    internal void InvalidatePathCache()
    {
        cacheExpiresAt = 0f;
        nextQueryTime = 0f;
    }

    private void Hear(GameplayNoise noise)
    {
        if (Time.timeScale == 0f || environment == null || !agent.isOnNavMesh)
            return;

        float range = GetRange(noise.Kind) * noise.Strength;
        if (!(range > 0f))
            return;

        Vector3 start = agent.nextPosition;
        float directDistance = Vector3.Distance(start, noise.Position);
        if (directDistance > range)
            return;

        float acousticDistance = MeasureAcousticDistance(
            start,
            noise.Position,
            useCache: true,
            out _
        );
        if (acousticDistance <= range && !float.IsInfinity(acousticDistance))
            NoiseHeard?.Invoke(noise, acousticDistance);
    }

    /// <summary>Измеряет слышимость в произвольной точке без кэша слуха и возвращает первый отрезок от игрока.</summary>
    internal float MeasureAcousticDistance(
        Vector3 listener,
        Vector3 source,
        out Vector3 directionFromSource
    ) => MeasureAcousticDistance(listener, source, useCache: false, out directionFromSource);

    private float MeasureAcousticDistance(
        Vector3 listener,
        Vector3 source,
        bool useCache,
        out Vector3 directionFromSource
    )
    {
        directionFromSource = Vector3.zero;
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask,
        };
        if (!navigation.TryProject(source, filter, out Vector3 projectedSource))
            return float.PositiveInfinity;

        // Проверяем и свободное пространство, и проходимость прямого отрезка для агента.
        if (
            !NavMesh.Raycast(listener, projectedSource, out _, filter)
            && navigation.IsClear(listener, source)
        )
        {
            directionFromSource = listener - projectedSource;
            return Vector3.Distance(listener, source);
        }

        float routeDistance = useCache
            ? GetRouteDistance(listener, projectedSource, filter)
            : CalculateRouteDistance(listener, projectedSource, filter, out directionFromSource);
        float projectionDistance = Vector3.Distance(projectedSource, source);
        return Mathf.Max(Vector3.Distance(listener, source), routeDistance + projectionDistance);
    }

    private float GetRange(MazeNoiseKind kind) =>
        kind switch
        {
            MazeNoiseKind.Breathing => breathingRange,
            MazeNoiseKind.Walking => walkingRange,
            MazeNoiseKind.Interaction => interactionRange,
            MazeNoiseKind.Sprinting => sprintingRange,
            _ => 0f,
        };

    private float GetRouteDistance(Vector3 start, Vector3 end, NavMeshQueryFilter filter)
    {
        float now = Time.time;
        if (
            now < cacheExpiresAt
            && cachedFilter.agentTypeID == filter.agentTypeID
            && cachedFilter.areaMask == filter.areaMask
            && (start - cachedStart).sqrMagnitude <= CacheMovement * CacheMovement
            && (end - cachedEnd).sqrMagnitude <= CacheMovement * CacheMovement
            && !NavMesh.Raycast(start, cachedStart, out _, filter)
            && !NavMesh.Raycast(end, cachedEnd, out _, filter)
        )
            return cachedDistance;

        if (now < nextQueryTime)
            return float.PositiveInfinity;

        nextQueryTime = now + QueryInterval;
        cacheExpiresAt = now + CacheLifetime;
        cachedStart = start;
        cachedEnd = end;
        cachedFilter = filter;
        cachedDistance = CalculateRouteDistance(start, end, filter, out _);
        return cachedDistance;
    }

    private float CalculateRouteDistance(
        Vector3 start,
        Vector3 end,
        NavMeshQueryFilter filter,
        out Vector3 directionFromEnd
    )
    {
        directionFromEnd = Vector3.zero;
        if (
            !NavMesh.CalculatePath(start, end, filter, path)
            || path.status != NavMeshPathStatus.PathComplete
        )
            return float.PositiveInfinity;

        Vector3[] corners = path.corners;
        if (corners.Length >= 2)
            directionFromEnd = corners[^2] - corners[^1];

        return MeasurePath(corners);
    }

    private float MeasurePath(Vector3[] corners)
    {
        float distance = 0f;
        Vector3 directionAtLastBend = Vector3.zero;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 segment = corners[i] - corners[i - 1];
            distance += segment.magnitude;
            if (segment.sqrMagnitude < 0.0001f)
                continue;

            if (directionAtLastBend == Vector3.zero)
            {
                directionAtLastBend = segment;
            }
            else if (
                bendAttenuation > 0f
                && Vector3.Angle(directionAtLastBend, segment) >= BendAngle
            )
            {
                // Один поворот коридора может состоять из нескольких небольших поворотов пути.
                distance += bendAttenuation;
                directionAtLastBend = segment;
            }
        }

        return distance;
    }
}
