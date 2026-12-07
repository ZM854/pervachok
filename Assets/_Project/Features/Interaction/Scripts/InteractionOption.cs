using System;
using UnityEngine;

/// <summary>Подключает существующее взаимодействие к общему выбору цели E.</summary>
public sealed class InteractionOption : IInteractable
{
    public Transform Owner { get; }
    public Transform InteractionPoint { get; }
    private readonly Func<bool> available;
    private readonly Action action;
    private readonly string prompt;

    public InteractionOption(
        Transform owner,
        Transform point,
        string text,
        Func<bool> canUse,
        Action use
    )
    {
        Owner = owner;
        InteractionPoint = point;
        prompt = text;
        available = canUse;
        action = use;
    }

    public bool CanInteract(PlayerInteraction player) => Owner != null && available();

    public string GetPrompt(PlayerInteraction player) => prompt;

    public void Interact(PlayerInteraction player)
    {
        if (CanInteract(player))
            action();
    }
}
