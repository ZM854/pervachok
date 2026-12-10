using UnityEngine;

/// <summary>Перемещает игрока относительно камеры и прижимает к опоре с учётом гравитации.</summary>
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController), typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerBreathHold))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float walkSpeed = 2.2f;

    [SerializeField, Min(0f)]
    private float sprintSpeed = 5.2f;

    [SerializeField, Min(0.1f)]
    private float gravity = 20f;

    [SerializeField, Min(0.1f)]
    private float maximumFallSpeed = 30f;

    private const float GroundedDownSpeed = 2f;

    private PlayerInputReader inputReader;
    private CharacterController controller;
    private PlayerStamina stamina;
    private PlayerBreathHold breathHold;
    private bool movementAllowed = true;
    private bool sprintAllowed = true;
    private float verticalSpeed;
    private float? viewYaw;

    /// <summary>Переносит контроллер к соответствующей плите без накопленного падения.</summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = wasEnabled;
        verticalSpeed = 0f;
        HorizontalVelocity = Vector3.zero;
        IsSprinting = false;
        SprintRequested = false;
        BreathHoldRequested = false;
    }

    /// <summary>Показывает, доступен ли бег при подходящем вводе.</summary>
    public bool CanSprint =>
        isActiveAndEnabled
        && movementAllowed
        && sprintAllowed
        && stamina != null
        && stamina.CanSprint
        && !breathHold.IsHoldingBreath;

    /// <summary>Показывает, была ли скорость бега применена хотя бы к части текущего шага.</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>Игрок просит перейти на бег в текущем шаге движения.</summary>
    internal bool SprintRequested { get; private set; }

    /// <summary>Игрок удерживает действие задержки дыхания в текущем кадре.</summary>
    internal bool BreathHoldRequested { get; private set; }

    /// <summary>Фактическая скорость на плоскости с учётом столкновений.</summary>
    public Vector3 HorizontalVelocity { get; private set; }

    /// <summary>Направление взгляда на плоскости для движения и выбора цели взаимодействия.</summary>
    internal Quaternion ViewRotation =>
        Quaternion.Euler(0f, viewYaw ?? transform.eulerAngles.y, 0f);

    /// <summary>Принимает текущий угол камеры до шага движения.</summary>
    internal void SetViewYaw(float yaw) => viewYaw = yaw;

    /// <summary>Ограничивает перемещение, сохраняя ввод камеры и задержки дыхания.</summary>
    public void SetMovementAllowed(bool allowed) => movementAllowed = allowed;

    /// <summary>Принимает разрешение на бег до шага движения.</summary>
    public void SetSprintAllowed(bool allowed)
    {
        sprintAllowed = allowed;
    }

    private void Awake()
    {
        inputReader = GetComponent<PlayerInputReader>();
        controller = GetComponent<CharacterController>();
        breathHold = GetComponent<PlayerBreathHold>();
        stamina = GetComponent<PlayerStamina>();
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        Vector2 input = movementAllowed
            ? Vector2.ClampMagnitude(inputReader.Move, 1f)
            : Vector2.zero;
        float deltaTime = Time.deltaTime;
        IsSprinting = false;
        HorizontalVelocity = Vector3.zero;
        SprintRequested = false;
        BreathHoldRequested = false;

        if (deltaTime <= 0f)
            return;

        // Пока ввод подавлен после перехода, сохраняем уже начатое удержание.
        BreathHoldRequested = inputReader.HoldBreathHeld;
        bool breathHeld =
            BreathHoldRequested
            || (inputReader.IsSuppressingTransitionInput && breathHold.IsHoldingBreath);
        float heldTime = breathHold.Advance(
            deltaTime,
            breathHeld,
            inputReader.HoldBreathPressed,
            inputReader.HoldBreathReleased,
            recover: false
        );
        if (heldTime > 0f)
            stamina.Advance(
                heldTime,
                sprintRequested: false,
                sprintPressed: false,
                isHoldingBreath: true
            );

        Vector3 horizontalMotion = Vector3.zero;
        float movementTime = deltaTime - heldTime;
        if (movementTime > 0f)
        {
            bool hasDirection = input != Vector2.zero;
            SprintRequested = hasDirection && sprintAllowed && inputReader.SprintHeld;
            float sprintTime = stamina.Advance(
                movementTime,
                SprintRequested,
                heldTime == 0f && inputReader.SprintPressed
            );
            IsSprinting = sprintTime > 0f;
            breathHold.AdvanceExertion(sprintTime, movementTime - sprintTime);

            if (hasDirection)
            {
                Quaternion rotation = ViewRotation;
                Vector3 direction = rotation * new Vector3(input.x, 0f, input.y);
                float distance = sprintSpeed * sprintTime + walkSpeed * (movementTime - sprintTime);
                if (distance > 0f)
                    transform.rotation = rotation;
                horizontalMotion = direction * distance;
            }
        }

        // Move сам не применяет гравитацию. Падение продолжается без WASD и при удержании C.
        verticalSpeed =
            controller.isGrounded && verticalSpeed <= 0f
                ? -GroundedDownSpeed
                : Mathf.Max(verticalSpeed - gravity * deltaTime, -maximumFallSpeed);
        Vector3 start = transform.position;
        CollisionFlags collisions = controller.Move(
            horizontalMotion + Vector3.up * (verticalSpeed * deltaTime)
        );
        if ((collisions & CollisionFlags.Below) != 0)
            verticalSpeed = -GroundedDownSpeed;
        Vector3 displacement = transform.position - start;
        displacement.y = 0f;
        HorizontalVelocity = displacement / deltaTime;
    }

    private void OnDisable()
    {
        IsSprinting = false;
        SprintRequested = false;
        BreathHoldRequested = false;
        HorizontalVelocity = Vector3.zero;
        verticalSpeed = 0f;
    }
}
