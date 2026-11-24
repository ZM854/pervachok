using UnityEngine;
using UnityEngine.AI;

/// <summary>Привязывает позиции к проходимой стороне геометрии уровня.</summary>
internal sealed class LevelNavigationQueries
{
    private const float ProjectionRadius = 0.8f;
    private const float ProjectionHeightLimit = 0.25f;
    private const float ClearanceRayHeight = 0.35f;

    private readonly Transform environment;
    private readonly RaycastHit[] clearanceHits = new RaycastHit[8];

    internal LevelNavigationQueries(Transform environment)
    {
        this.environment = environment;
    }

    internal bool TryProject(Vector3 position, NavMeshQueryFilter filter, out Vector3 projected)
    {
        projected = default;
        if (
            !NavMesh.SamplePosition(position, out NavMeshHit hit, ProjectionRadius, filter)
            || Mathf.Abs(hit.position.y - position.y) > ProjectionHeightLimit
            || !IsClear(hit.position, position)
        )
            return false;

        projected = hit.position;
        return true;
    }

    internal bool IsClear(Vector3 start, Vector3 end)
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
