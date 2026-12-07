using UnityEngine;

/// <summary>Следует за игроком со спины и меняет вертикальный наклон по вводу мыши.</summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Camera))]
public sealed class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField]
    private PlayerInputReader target;

    [SerializeField, Min(0f)]
    private float mouseSensitivity = 0.15f;

    [SerializeField, Min(0f)]
    private float verticalSensitivity = 0.15f;

    [SerializeField, Min(0f)]
    private float focusHeight = 1.45f;

    [SerializeField, Min(0.1f)]
    private float distance = 3.3380383f;

    [SerializeField, Range(-85f, 85f)]
    private float initialPitch = 16.534838f;

    [SerializeField, Range(-85f, 85f)]
    private float minimumPitch = -20f;

    [SerializeField, Range(-85f, 85f)]
    private float maximumPitch = 55f;

    private const float WallClearance = 0.02f;
    private readonly RaycastHit[] obstructionHits = new RaycastHit[8];
    private Camera viewCamera;
    private float pitch;

    /// <summary>Наклон камеры, сохраняемый при переходе между этажами.</summary>
    public float Pitch => pitch;

    public void RestorePitch(float value) => pitch = ClampPitch(value);

    private void Awake()
    {
        viewCamera = GetComponent<Camera>();
        pitch = ClampPitch(initialPitch);
    }

    private void Update()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        Vector2 look = target.Look;
        target.transform.Rotate(0f, look.x * mouseSensitivity, 0f, Space.World);
        pitch = ClampPitch(pitch - look.y * verticalSensitivity);
    }

    private void LateUpdate()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        Transform player = target.transform;
        Vector3 focus = player.position + Vector3.up * focusHeight;
        Vector3 offsetDirection = Quaternion.AngleAxis(pitch, player.right) * -player.forward;
        float cameraDistance = FindClearDistance(focus, offsetDirection, player);
        transform.SetPositionAndRotation(
            focus + offsetDirection * cameraDistance,
            Quaternion.LookRotation(-offsetDirection)
        );
    }

    private float ClampPitch(float value)
    {
        float lower = Mathf.Clamp(Mathf.Min(minimumPitch, maximumPitch), -85f, 85f);
        float upper = Mathf.Clamp(Mathf.Max(minimumPitch, maximumPitch), -85f, 85f);
        return Mathf.Clamp(value, lower, upper);
    }

    private float FindClearDistance(Vector3 focus, Vector3 direction, Transform player)
    {
        // Сфера охватывает углы ближней плоскости камеры, которые может пропустить луч.
        float near = viewCamera.nearClipPlane;
        float halfHeight = Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * near;
        float halfWidth = halfHeight * viewCamera.aspect;
        float radius = new Vector3(halfWidth, halfHeight, near).magnitude;
        RaycastHit[] hits = obstructionHits;
        int hitCount = Physics.SphereCastNonAlloc(
            focus,
            radius,
            direction,
            hits,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        if (hitCount == hits.Length)
        {
            hits = Physics.SphereCastAll(
                focus,
                radius,
                direction,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            hitCount = hits.Length;
        }

        float clearDistance = distance;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = hits[i];
            if (!hit.collider.transform.IsChildOf(player))
                clearDistance = Mathf.Min(clearDistance, hit.distance - WallClearance);
        }

        return Mathf.Max(0.01f, clearDistance);
    }
}
