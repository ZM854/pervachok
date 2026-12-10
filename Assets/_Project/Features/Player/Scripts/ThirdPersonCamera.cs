using UnityEngine;

/// <summary>Следует за игроком и вращается вокруг него по вводу мыши.</summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Camera))]
public sealed class ThirdPersonCamera : MonoBehaviour
{
    private sealed class CaptureShot
    {
        public Transform Eyes;
        public Transform Face;
        public Pose InitialPose;
        public float InitialFov;
        public float InitialNearPlane;
        public float StartedAt;
        public float TurnDuration;
        public float CloseUpDuration;
        public float FieldOfView;
        public float ShakeDegrees;
        public bool Held;
    }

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
    private const float CaptureRetreat = 0.28f;
    private const float ShakeAttackFraction = 0.07f;
    private const float ShakeMetresPerDegree = 0.008f;
    private readonly RaycastHit[] obstructionHits = new RaycastHit[8];
    private Camera viewCamera;
    private PlayerMovement movement;
    private float yaw;
    private float pitch;
    private CaptureShot capture;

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

    /// <summary>Передаёт управление текущей камерой постановочному крупному плану.</summary>
    public void BeginCaptureShot(
        Transform eyes,
        Transform face,
        float turnDuration,
        float closeUpDuration,
        float fieldOfView,
        float shakeDegrees
    )
    {
        ClearCaptureShot();
        capture = new CaptureShot
        {
            Eyes = eyes,
            Face = face,
            InitialPose = new Pose(transform.position, transform.rotation),
            InitialFov = viewCamera.fieldOfView,
            InitialNearPlane = viewCamera.nearClipPlane,
            StartedAt = Time.unscaledTime,
            TurnDuration = Mathf.Max(0.01f, turnDuration),
            CloseUpDuration = Mathf.Max(0.01f, closeUpDuration),
            FieldOfView = fieldOfView,
            ShakeDegrees = shakeDegrees,
        };
        viewCamera.nearClipPlane = Mathf.Min(viewCamera.nearClipPlane, 0.06f);
    }

    /// <summary>Удерживает крупный план на время показа экрана поражения.</summary>
    public void HoldCaptureShot()
    {
        if (capture == null)
            return;
        ApplyCaptureShot(1f, 0f, 0f);
        capture.Held = true;
    }

    /// <summary>Возвращает параметры объектива, заданные для обычной игры.</summary>
    public void ClearCaptureShot()
    {
        if (capture == null)
            return;
        if (viewCamera != null)
        {
            viewCamera.fieldOfView = capture.InitialFov;
            viewCamera.nearClipPlane = capture.InitialNearPlane;
        }
        capture = null;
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
        if (target == null || capture != null || Time.timeScale == 0f)
            return;

        Vector2 look = target.Look;
        SetViewAngles(yaw + look.x * mouseSensitivity, pitch - look.y * verticalSensitivity);
    }

    private void LateUpdate()
    {
        if (capture != null)
        {
            if (!capture.Held)
                UpdateCaptureShot();
            return;
        }

        if (target == null || Time.timeScale == 0f)
            return;

        Transform player = target.transform;
        Vector3 focus = player.position + Vector3.up * (focusHeight + VerticalOffset);
        Vector3 offsetDirection = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
        float cameraDistance = FindClearDistance(focus, offsetDirection, distance, player);
        transform.SetPositionAndRotation(
            focus + offsetDirection * cameraDistance,
            Quaternion.LookRotation(-offsetDirection)
        );
    }

    private void UpdateCaptureShot()
    {
        float elapsed = Time.unscaledTime - capture.StartedAt;
        float remainingTurn = 1f - Mathf.Clamp01(elapsed / capture.TurnDuration);
        float blend = 1f - remainingTurn * remainingTurn * remainingTurn;

        // Толчок начинается на крупном плане и затухает к экрану поражения.
        float shakeTime = Mathf.Max(0f, elapsed - capture.TurnDuration);
        float progress = Mathf.Clamp01(shakeTime / capture.CloseUpDuration);
        float attack = Mathf.Clamp01(progress / ShakeAttackFraction);
        float decay = 1f - progress;
        ApplyCaptureShot(blend, shakeTime, capture.ShakeDegrees * attack * decay * decay);
    }

    private void ApplyCaptureShot(float blend, float elapsed, float shake)
    {
        if (capture.Eyes == null || capture.Face == null)
            return;

        viewCamera.fieldOfView = Mathf.Lerp(capture.InitialFov, capture.FieldOfView, blend);
        Vector3 eyes = capture.Eyes.position;
        Vector3 face = capture.Face.position;
        Vector3 retreat = Vector3.ProjectOnPlane(eyes - face, Vector3.up).normalized;
        Vector3 vibration = new(
            Mathf.Sin(elapsed * 83f) * 0.68f,
            Mathf.Sin(elapsed * 64f) * 0.8f,
            Mathf.Sin(elapsed * 73f)
        );
        Vector3 lateral = Vector3.Cross(retreat, Vector3.up);
        Vector3 shakeOffset =
            (lateral * vibration.y + Vector3.up * vibration.x) * (shake * ShakeMetresPerDegree);
        Vector3 requested = Vector3.Lerp(
            capture.InitialPose.position,
            eyes + retreat * CaptureRetreat + shakeOffset,
            blend
        );
        Vector3 fromEyes = requested - eyes;
        float travel = fromEyes.magnitude;
        Vector3 position = eyes;
        if (travel > 0.001f)
        {
            Vector3 direction = fromEyes / travel;
            Transform ignoredPlayer = target != null ? target.transform : capture.Eyes.parent;
            position +=
                direction
                * Mathf.Min(travel, FindClearDistance(eyes, direction, travel, ignoredPlayer));
        }

        Vector3 aim = face - position;
        Quaternion directionToFace =
            aim.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(aim)
                : capture.InitialPose.rotation;
        Quaternion rotation = Quaternion.Slerp(
            capture.InitialPose.rotation,
            directionToFace,
            blend
        );
        transform.SetPositionAndRotation(position, rotation * Quaternion.Euler(vibration * shake));
    }

    private void OnDisable() => ClearCaptureShot();

    private float ClampPitch(float value)
    {
        float lower = Mathf.Clamp(Mathf.Min(minimumPitch, maximumPitch), -85f, 85f);
        float upper = Mathf.Clamp(Mathf.Max(minimumPitch, maximumPitch), -85f, 85f);
        return Mathf.Clamp(value, lower, upper);
    }

    private float FindClearDistance(
        Vector3 focus,
        Vector3 direction,
        float maximumDistance,
        Transform player
    )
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
            maximumDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        if (hitCount == hits.Length)
        {
            hits = Physics.SphereCastAll(
                focus,
                radius,
                direction,
                maximumDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            hitCount = hits.Length;
        }

        float clearDistance = maximumDistance;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = hits[i];
            if (!hit.collider.transform.IsChildOf(player))
                clearDistance = Mathf.Min(clearDistance, hit.distance - WallClearance);
        }

        return Mathf.Max(0.01f, clearDistance);
    }
}
