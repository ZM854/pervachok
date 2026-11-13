using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerInputReader : MonoBehaviour
{
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction sprintAction;
    private InputAction interactAction;
    private InputAction holdBreathAction;

    private bool gameplayInputEnabled = true;
    private bool applicationHasFocus;
    private int blockedThroughFrame = -1;

    private bool CanReadInput =>
        isActiveAndEnabled
        && gameplayInputEnabled
        && applicationHasFocus
        && Time.frameCount > blockedThroughFrame
        && moveAction != null;

    public Vector2 Move => CanReadInput ? moveAction.ReadValue<Vector2>() : Vector2.zero;

    public Vector2 Look => CanReadInput ? lookAction.ReadValue<Vector2>() : Vector2.zero;

    public bool SprintHeld => CanReadInput && sprintAction.IsPressed();

    public bool SprintPressed => CanReadInput && sprintAction.WasPressedThisFrame();

    public bool HoldBreathHeld => CanReadInput && holdBreathAction.IsPressed();

    public bool HoldBreathPressed => CanReadInput && holdBreathAction.WasPressedThisFrame();

    /// <summary>Показывает, отпускали ли кнопку задержки дыхания в текущем кадре.</summary>
    public bool HoldBreathReleased => CanReadInput && holdBreathAction.WasReleasedThisFrame();

    public bool InteractPressed => CanReadInput && interactAction.WasPressedThisFrame();

    private void OnEnable()
    {
        applicationHasFocus = Application.isFocused;
        IgnoreTransitionInput();
    }

    private void Start()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions == null)
        {
            Debug.LogError(
                "Assign the project-wide Input Actions asset before using PlayerInputReader.",
                this
            );
            return;
        }

        InputActionMap playerMap = actions.FindActionMap("Player", throwIfNotFound: true);

        lookAction = playerMap.FindAction("Look", throwIfNotFound: true);
        sprintAction = playerMap.FindAction("Sprint", throwIfNotFound: true);
        interactAction = playerMap.FindAction("Interact", throwIfNotFound: true);
        holdBreathAction = playerMap.FindAction("HoldBreath", throwIfNotFound: true);
        moveAction = playerMap.FindAction("Move", throwIfNotFound: true);
    }

    public void SetGameplayInputEnabled(bool enabled)
    {
        if (gameplayInputEnabled == enabled)
            return;

        gameplayInputEnabled = enabled;
        if (enabled)
            IgnoreTransitionInput();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        applicationHasFocus = hasFocus;
        if (hasFocus)
            IgnoreTransitionInput();
    }

    private void IgnoreTransitionInput()
    {
        // Queued events and device resync may reach Input System in the next frame.
        blockedThroughFrame = Time.frameCount + 1;
    }
}
