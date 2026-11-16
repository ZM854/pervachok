using UnityEngine;

/// <summary>Задаёт объём комнаты или коридора. Положение объекта служит опорной точкой.</summary>
[DisallowMultipleComponent]
public sealed class MazeArea : MonoBehaviour
{
    [SerializeField]
    private Vector3 size = new(4f, 4.4f, 4f);

    private Bounds Volume => new(new Vector3(0f, size.y * 0.5f - 0.2f, 0f), size);

    /// <summary>Точка внутри области, через которую можно проложить маршрут.</summary>
    public Vector3 Waypoint => transform.position;

    internal bool Contains(Vector3 position)
    {
        Bounds volume = Volume;
        // Допуск перекрывает погрешность расчёта совпадающих граней соседних объёмов.
        volume.Expand(0.0002f);
        return volume.Contains(transform.InverseTransformPoint(position));
    }

    internal void DrawVolume()
    {
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Bounds volume = Volume;
        Gizmos.DrawWireCube(volume.center, volume.size);
        Gizmos.matrix = previous;
    }

    private void OnDrawGizmosSelected()
    {
        DrawVolume();
    }
}
