using UnityEngine;

/// <summary>Передаёт позицию отладочной цели тестовому объекту в сцене лабиринта.</summary>
[DisallowMultipleComponent]
public sealed class MazeRouteDebugTarget : MonoBehaviour
{
    [SerializeField]
    private MazeRouteFollower follower;

    private void Update()
    {
        if (Time.timeScale != 0f && follower != null)
            follower.SetDestination(transform.position);
    }

    private void OnDisable()
    {
        if (follower != null)
            follower.ClearDestination();
    }
}
