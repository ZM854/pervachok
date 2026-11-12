using UnityEngine;

/// <summary>Следует за игроком и удерживает камеру у него за спиной.</summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Camera))]
public sealed class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField]
    private PlayerInputReader target;

    [SerializeField, Min(0f)]
    private float mouseSensitivity = 0.15f;

    [SerializeField, Min(0f)]
    private float focusHeight = 1.45f;

    [SerializeField, Min(0.1f)]
    private float distance = 3.2f;

    [SerializeField, Min(0f)]
    private float heightAboveFocus = 0.95f;

    private void Update()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        // Игрок и камера используют один горизонтальный поворот.
        target.transform.Rotate(0f, target.Look.x * mouseSensitivity, 0f, Space.World);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Transform player = target.transform;
        Vector3 focus = player.position + Vector3.up * focusHeight;
        Vector3 offset = Vector3.up * heightAboveFocus - player.forward * distance;
        Vector3 cameraPosition = focus + offset;
        // При препятствии приближаем камеру к игроку вдоль линии обзора.
        if (
            Physics.Linecast(
                focus,
                cameraPosition,
                out RaycastHit hit,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            )
        )
            cameraPosition = focus + offset.normalized * Mathf.Max(0.05f, hit.distance - 0.1f);

        transform.SetPositionAndRotation(
            cameraPosition,
            Quaternion.LookRotation(focus - cameraPosition)
        );
    }
}
