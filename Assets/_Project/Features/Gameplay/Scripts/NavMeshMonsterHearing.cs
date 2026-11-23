using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Проверяет слышимость игрового шума по проходимой геометрии уровня.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class NavMeshMonsterHearing : MonoBehaviour
{
    private const float ProjectionRadius = 0.8f;
    private const float ProjectionHeightLimit = 0.25f;
    private const float ClearanceRayHeight = 0.35f;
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

    private readonly RaycastHit[] clearanceHits = new RaycastHit[8];

    private NavMeshAgent agent;
    private NavMeshPath path;
    private Vector3 cachedStart;
    private Vector3 cachedEnd;
    private NavMeshQueryFilter cachedFilter;
    private float cachedDistance;
    private float cacheExpiresAt;
    private float nextQueryTime;

    /// <summary>Передаёт услышанный сигнал и его акустическое расстояние в метрах.</summary>
    public event Action<GameplayNoise, float> NoiseHeard;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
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

        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask,
        };
        if (
            !NavMesh.SamplePosition(noise.Position, out NavMeshHit source, ProjectionRadius, filter)
            || Mathf.Abs(source.position.y - noise.Position.y) > ProjectionHeightLimit
            || !IsClear(source.position, noise.Position)
        )
            return;

        // Проверяем и свободное пространство, и проходимость прямого отрезка для агента.
        if (
            !NavMesh.Raycast(start, source.position, out _, filter)
            && IsClear(start, noise.Position)
        )
        {
            NoiseHeard?.Invoke(noise, directDistance);
            return;
        }

        float routeDistance = GetRouteDistance(start, source.position, filter);
        float projectionDistance = Vector3.Distance(source.position, noise.Position);
        float acousticDistance = Mathf.Max(directDistance, routeDistance + projectionDistance);
        if (acousticDistance <= range)
            NoiseHeard?.Invoke(noise, acousticDistance);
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
        cachedDistance = float.PositiveInfinity;
        if (
            NavMesh.CalculatePath(start, end, filter, path)
            && path.status == NavMeshPathStatus.PathComplete
        )
            cachedDistance = MeasurePath(path.corners);

        return cachedDistance;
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

    private bool IsClear(Vector3 start, Vector3 end)
    {
        Vector3 origin = start + Vector3.up * ClearanceRayHeight;
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        if (distance <= 0.001f)
            return true;

        direction /= distance;
        int count = Physics.RaycastNonAlloc(
            origin,
            direction,
            clearanceHits,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        // При заполнении буфера Unity может вернуть лишь часть препятствий.
        RaycastHit[] hits = clearanceHits;
        if (count == hits.Length)
        {
            hits = Physics.RaycastAll(
                origin,
                direction,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            count = hits.Length;
        }

        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(environment))
                return false;
        }

        return true;
    }
}
