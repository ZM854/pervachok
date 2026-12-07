using UnityEngine;

/// <summary>Передаёт найденный предмет в инвентарь и убирает его с уровня.</summary>
public sealed class CookingPickup : MonoBehaviour, IInteractable
{
    [SerializeField]
    private bool isPot;

    [SerializeField]
    private Transform interactionPoint;
    public Transform InteractionPoint => interactionPoint != null ? interactionPoint : transform;

    public bool CanInteract(PlayerInteraction player) =>
        isActiveAndEnabled
        && player.Inventory != null
        && (isPot ? !player.Inventory.FoundPot : !player.Inventory.FoundSausage);

    public string GetPrompt(PlayerInteraction player) =>
        isPot ? "E — Взять кастрюлю" : "E — Взять сосиску";

    public void Interact(PlayerInteraction player)
    {
        if (CanInteract(player) && player.Inventory.Collect(isPot))
        {
            player.Scenario?.Say(
                isPot ? "Ей явно здесь не место..." : "Надеюсь, об этом никто не узнает..."
            );
            gameObject.SetActive(false);
        }
    }
}
