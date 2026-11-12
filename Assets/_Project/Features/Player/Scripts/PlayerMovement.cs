using UnityEngine;

/// <summary>Перемещает игрока по плоскости относительно поворота камеры.</summary>
[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float walkSpeed = 2.2f;

    [SerializeField, Min(0f)]
    private float sprintSpeed = 4f;

    private PlayerInputReader inputReader;
    private CharacterController controller;
    private bool sprintAllowed = true;

    /// <summary>Показывает, выбрана ли скорость бега на текущем шаге.</summary>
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
    }

    private void Update()
    {
        Vector2 input = Vector2.ClampMagnitude(inputReader.Move, 1f);
        float deltaTime = Time.deltaTime;
        IsSprinting =
            deltaTime > 0f && input != Vector2.zero && sprintAllowed && inputReader.SprintHeld;
        HorizontalVelocity = Vector3.zero;

        if (input == Vector2.zero || deltaTime <= 0f)
            return;

        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 direction = yaw * new Vector3(input.x, 0f, input.y);
        float speed = IsSprinting ? sprintSpeed : walkSpeed;
        Vector3 start = transform.position;
        controller.Move(direction * (speed * deltaTime));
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
