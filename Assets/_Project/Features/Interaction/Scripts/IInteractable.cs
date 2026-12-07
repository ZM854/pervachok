using UnityEngine;

/// <summary>Описывает одну доступную игроку цель действия E.</summary>
public interface IInteractable
{
    Transform InteractionPoint { get; }
    bool CanInteract(PlayerInteraction player);
    string GetPrompt(PlayerInteraction player);
    void Interact(PlayerInteraction player);
}
