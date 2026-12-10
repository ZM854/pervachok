using UnityEngine;

/// <summary>Следует за игроком и вращается вокруг него по вводу мыши.</summary>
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

    /// <summary>Временное вертикальное смещение камеры во время поездки.</summary>
    public float VerticalOffset { get; set; }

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
    private PlayerMovement movement;
    private float yaw;
    private float pitch;

    /// <summary>Горизонтальный угол камеры в мировых координатах.</summary>
    public float Yaw => yaw;

    /// <summary>Наклон камеры, сохраняемый при переходе между этажами.</summary>
    public float Pitch => pitch;

    /// <summary>Задаёт ракурс камеры и направление управления игроком в одном кадре.</summary>
    public void SetViewAngles(float yaw, float pitch)
    {
        this.yaw = Mathf.Repeat(yaw, 360f);
        this.pitch = ClampPitch(pitch);
        if (movement != null)
            movement.SetViewYaw(this.yaw);
    }

    private void Awake()
    {
        viewCamera = GetComponent<Camera>();
        if (target != null)
            target.TryGetComponent(out movement);
        SetViewAngles(
            target != null ? target.transform.eulerAngles.y : transform.eulerAngles.y,
            initialPitch
        );
    }

    private void Update()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        Vector2 look = target.Look;
        SetViewAngles(yaw + look.x * mouseSensitivity, pitch - look.y * verticalSensitivity);
    }

    private void LateUpdate()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        Transform player = target.transform;
        Vector3 focus = player.position + Vector3.up * (focusHeight + VerticalOffset);
        Vector3 offsetDirection = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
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
