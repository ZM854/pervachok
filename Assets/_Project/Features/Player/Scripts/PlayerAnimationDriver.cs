using UnityEngine;

[RequireComponent(typeof(PlayerMovement), typeof(PlayerBreathHold))]
public class PlayerAnimationDriver : MonoBehaviour
{
    [SerializeField] private Animator animator;

    private static readonly int IsMoving = Animator.StringToHash("IsMoving");
    private static readonly int IsHoldingBreath = Animator.StringToHash("IsHoldingBreath");
    private static readonly int WalkSpeedMultiplier = Animator.StringToHash("WalkSpeedMultiplier");
    private const float MinimumSpeed = 0.05f;

    private PlayerMovement movement;
    private PlayerBreathHold breathHold;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        breathHold = GetComponent<PlayerBreathHold>();
    }

    private void LateUpdate()
    {
        if (animator == null)
            return;

        bool isMoving = movement.HorizontalVelocity.sqrMagnitude > MinimumSpeed * MinimumSpeed;
        float walkMultiplier = isMoving && movement.IsSprinting ? 1.5f : 1f;

        animator.SetBool(IsMoving, isMoving);
        animator.SetBool(IsHoldingBreath, breathHold.IsHoldingBreath);
        animator.SetFloat(WalkSpeedMultiplier, walkMultiplier);
    }
}