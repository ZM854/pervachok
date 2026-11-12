using UnityEngine;

[RequireComponent(typeof(PlayerInputReader), typeof(CharacterController))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0f)] private float walkSpeed = 2.2f;

    private PlayerInputReader inputReader;
    private CharacterController controller;

    private void Awake()
    {
        inputReader = GetComponent<PlayerInputReader>();
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        Vector2 input = Vector2.ClampMagnitude(inputReader.Move, 1f);
        if (input == Vector2.zero)
            return;

        Vector3 direction = new Vector3(input.x, 0f, input.y);
        controller.Move(direction * (walkSpeed * Time.deltaTime));
    }
}
