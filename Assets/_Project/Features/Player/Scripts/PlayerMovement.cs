using UnityEngine;

/// <summary>Перемещает игрока по плоскости относительно поворота камеры.</summary>
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController), typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerBreathHold))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float walkSpeed = 2.2f;

    [SerializeField, Min(0f)]
    private float sprintSpeed = 4f;

    private PlayerInputReader inputReader;
    private CharacterController controller;
    private PlayerStamina stamina;
    private PlayerBreathHold breathHold;
    private bool sprintAllowed = true;

    /// <summary>Показывает, доступен ли бег при подходящем вводе.</summary>
    public bool CanSprint =>
        isActiveAndEnabled
        && sprintAllowed
        && stamina != null
        && stamina.CanSprint
        && !breathHold.IsHoldingBreath;

    /// <summary>Показывает, была ли скорость бега применена хотя бы к части текущего шага.</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>Фактическая скорость на плоскости с учётом столкновений.</summary>
    public Vector3 HorizontalVelocity { get; private set; }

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

        Vector2 input = Vector2.ClampMagnitude(inputReader.Move, 1f);
        float deltaTime = Time.deltaTime;
        IsSprinting = false;
        HorizontalVelocity = Vector3.zero;

        if (deltaTime <= 0f)
            return;

        // Пока ввод подавлен после перехода, сохраняем уже начатое удержание.
        bool breathHeld =
            inputReader.HoldBreathHeld
            || (inputReader.IsSuppressingTransitionInput && breathHold.IsHoldingBreath);
        float heldTime = breathHold.Advance(
            deltaTime,
            breathHeld,
            inputReader.HoldBreathPressed,
            inputReader.HoldBreathReleased
        );
        if (heldTime > 0f)
            stamina.Advance(
                heldTime,
                sprintRequested: false,
                sprintPressed: false,
                isHoldingBreath: true
            );

        float movementTime = deltaTime - heldTime;
        if (movementTime <= 0f)
            return;

        bool hasDirection = input != Vector2.zero;
        float sprintTime = stamina.Advance(
            movementTime,
            hasDirection && sprintAllowed && inputReader.SprintHeld,
            heldTime == 0f && inputReader.SprintPressed
        );
        IsSprinting = sprintTime > 0f;

        if (!hasDirection)
            return;

        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 direction = yaw * new Vector3(input.x, 0f, input.y);
        float distance = sprintSpeed * sprintTime + walkSpeed * (movementTime - sprintTime);
        Vector3 start = transform.position;
        controller.Move(direction * distance);
        Vector3 displacement = transform.position - start;
        displacement.y = 0f;
        HorizontalVelocity = displacement / deltaTime;
    }

    private void OnDisable()
    {
        IsSprinting = false;
        HorizontalVelocity = Vector3.zero;
    }
}
