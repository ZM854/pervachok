using UnityEngine;

/// <summary>Обозначает комнату и допустимые точки появления монстра.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class MonsterRoomArea : MonoBehaviour
{
    [SerializeField]
    private BoxCollider roomBounds;

    [SerializeField]
    private Transform[] spawnPoints = System.Array.Empty<Transform>();

    /// <summary>Размеченные точки появления внутри комнаты.</summary>
    public Transform[] SpawnPoints => spawnPoints;

    /// <summary>Проверяет принадлежность позиции комнате в локальных координатах.</summary>
    public bool Contains(Vector3 position)
    {
        if (roomBounds == null)
            return false;

        Vector3 local = roomBounds.transform.InverseTransformPoint(position) - roomBounds.center;

        Vector3 half = roomBounds.size * 0.5f;

        return Mathf.Abs(local.x) <= half.x
            && Mathf.Abs(local.z) <= half.z
            && Mathf.Abs(local.y) <= half.y + 0.2f;
    }

    private void Reset()
    {
        roomBounds = GetComponent<BoxCollider>();
        roomBounds.isTrigger = true;
    }
}
