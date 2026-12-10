using UnityEngine;

/// <summary>Передаёт открытие холодильника сценарию вступления.</summary>
public sealed class RefrigeratorInteraction : MonoBehaviour, IInteractable
{
    [SerializeField]
    private Transform interactionPoint;

    public Transform InteractionPoint => interactionPoint;

    public bool CanInteract(PlayerInteraction player) =>
        isActiveAndEnabled && player.Scenario != null && player.Scenario.CanOpenRefrigerator;

    public string GetPrompt(PlayerInteraction player) => "E — Открыть холодильник";

    public void Interact(PlayerInteraction player)
    {
        if (CanInteract(player))
            player.Scenario.OpenRefrigerator();
    }
}
