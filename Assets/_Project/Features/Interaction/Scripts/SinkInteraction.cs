using UnityEngine;

/// <summary>Позволяет необязательно наполнить найденную кастрюлю до установки на плиту.</summary>
public sealed class SinkInteraction : MonoBehaviour, IInteractable
{
    [SerializeField]
    private Transform interactionPoint;
    private CookingEffects effects;
    public Transform InteractionPoint => interactionPoint != null ? interactionPoint : transform;

    public bool CanInteract(PlayerInteraction player) =>
        isActiveAndEnabled
        && player.Inventory != null
        && player.Inventory.FoundPot
        && !player.Inventory.HasWater
        && !player.Inventory.MealPlaced;

    public string GetPrompt(PlayerInteraction player) => "E — Наполнить кастрюлю водой";

    public void Interact(PlayerInteraction player)
    {
        if (!CanInteract(player))
            return;
        player.Inventory.FillWater();
        effects ??= gameObject.AddComponent<CookingEffects>();
        effects.PlayWater();
        player.Scenario?.Say("Теперь можно поставить кастрюлю на плиту.");
    }
}
