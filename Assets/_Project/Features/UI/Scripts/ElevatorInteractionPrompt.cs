using UnityEngine;

/// <summary>Показывает подсказку лифта внизу экрана поверх изображения игры.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(110)]
public sealed class ElevatorInteractionPrompt : MonoBehaviour
{
    [SerializeField]
    private PlayerElevatorInteraction interaction;

    [SerializeField]
    private GameObject prompt;

    private void LateUpdate()
    {
        bool visible =
            Time.timeScale > 0f
            && interaction != null
            && interaction.isActiveAndEnabled
            && interaction.CurrentTarget != null;
        if (prompt != null && prompt.activeSelf != visible)
            prompt.SetActive(visible);
    }

    private void OnDisable()
    {
        if (prompt != null)
            prompt.SetActive(false);
    }
}
