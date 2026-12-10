using System.Collections;
using UnityEngine;

/// <summary>Управляет готовкой с водой или без неё и запускает аномалию при попытке забрать еду.</summary>
public sealed class CookingStation : MonoBehaviour, IInteractable
{
    public enum CookingState
    {
        Empty,
        Cooking,
        Ready,
        Removed,
    }

    [SerializeField]
    private Transform interactionPoint;

    [SerializeField]
    private GameObject mealVisuals;

    [SerializeField]
    private GameObject dryPot;

    [SerializeField]
    private GameObject filledPot;

    [SerializeField]
    private GameObject rawSausage;

    [SerializeField]
    private GameObject cookedSausage;

    [SerializeField]
    private Transform effectPoint;

    [SerializeField]
    private Material cloudMaterial;

    [SerializeField]
    private AudioClip boilingLoop;

    [SerializeField, Min(1f)]
    private float cookingDuration = 8f;
    private CookingEffects effects;
    private System.Action finishReturnedMeal;
    public CookingState State { get; private set; }
    public Transform InteractionPoint => interactionPoint != null ? interactionPoint : transform;

    private void Awake()
    {
        if (mealVisuals != null)
            mealVisuals.SetActive(false);
        effects = gameObject.AddComponent<CookingEffects>();
    }

    public bool CanInteract(PlayerInteraction player) =>
        isActiveAndEnabled
        && player.Inventory != null
        && (
            finishReturnedMeal != null
            || (
                player.Scenario != null
                && player.Scenario.CookingUnlocked
                && !player.Scenario.AnomalyStarted
                && (
                    State == CookingState.Ready
                    || (
                        State == CookingState.Empty
                        && player.Inventory.FoundPot
                        && player.Inventory.FoundSausage
                    )
                )
            )
        );

    public string GetPrompt(PlayerInteraction player)
    {
        if (finishReturnedMeal != null)
            return player.Inventory.MealEaten ? "E — Вернуться в меню" : "E — Съесть сосиску";
        return State == CookingState.Ready
            ? "E — Забрать кастрюлю"
            : "E — Поставить кастрюлю и сосиску";
    }

    public void Interact(PlayerInteraction player)
    {
        if (!CanInteract(player))
            return;
        if (finishReturnedMeal != null)
        {
            finishReturnedMeal();
            return;
        }
        if (State == CookingState.Ready)
        {
            player.Scenario.BeginAnomaly(this);
            return;
        }
        State = CookingState.Cooking;
        bool water = player.Inventory.HasWater;
        player.Inventory.PlaceMeal();
        mealVisuals.SetActive(true);
        dryPot.SetActive(!water);
        filledPot.SetActive(water);
        rawSausage.SetActive(true);
        cookedSausage.SetActive(false);
        effects.BeginCooking(effectPoint, water, cloudMaterial, boilingLoop);
        player.Scenario.PreloadAnomaly();
        player.Scenario.Say(water ? "Нужно немного подождать…" : "Кажется, чего-то не хватает…");
        StartCoroutine(Cook(player));
    }

    private IEnumerator Cook(PlayerInteraction player)
    {
        yield return new WaitForSeconds(cookingDuration);
        State = CookingState.Ready;
        effects.StopCookingSound();
        rawSausage.SetActive(false);
        cookedSausage.SetActive(true);
        player.Inventory.FinishCooking();
        player.Scenario.Say("Готово. Можно забирать.");
    }

    public void RemoveMeal()
    {
        State = CookingState.Removed;
        mealVisuals.SetActive(false);
        effects.StopCooking();
    }

    /// <summary>Возвращает готовую еду на плиту после поездки.</summary>
    public void RestoreMeal(bool water, System.Action onFinish)
    {
        finishReturnedMeal = onFinish;
        State = CookingState.Ready;
        mealVisuals.SetActive(true);
        dryPot.SetActive(!water);
        filledPot.SetActive(water);
        rawSausage.SetActive(false);
        cookedSausage.SetActive(true);
    }

    /// <summary>Убирает съеденную сосиску, оставляя кастрюлю на плите.</summary>
    public void ShowEatenMeal()
    {
        State = CookingState.Removed;
        cookedSausage.SetActive(false);
    }
}
