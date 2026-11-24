using UnityEngine;

/// <summary>Показывает подсказку для выбранного игроком телевизора.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(110)]
public sealed class TelevisionInteractionPrompt : MonoBehaviour
{
    [SerializeField]
    private PlayerTelevisionInteraction interaction;

    [SerializeField]
    private LevelAttempt attempt;

    [SerializeField]
    private GameObject prompt;

    private void LateUpdate()
    {
        // К этому моменту LevelAttempt уже обработал паузу или исход кадра.
        bool visible =
            attempt != null
            && attempt.State == LevelAttempt.AttemptState.Playing
            && interaction != null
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
