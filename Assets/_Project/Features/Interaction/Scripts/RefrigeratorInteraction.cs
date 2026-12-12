using UnityEngine;

/// <summary>Открывает холодильник и показывает запах до успешного урока задержки дыхания.</summary>
public sealed class RefrigeratorInteraction : MonoBehaviour, IInteractable
{
    [SerializeField]
    private Transform interactionPoint;

    [SerializeField]
    private Material smokeMaterial;

    [SerializeField, Min(0.1f)]
    private float smokeSizeMultiplier = 10f;

    [SerializeField]
    private Color smokeColor = new(0.2f, 0.75f, 0.08f, 0.4f);

    private CookingEffects smoke;
    private DormitoryIntroScenario scenario;
    private bool smokeFading;

    public Transform InteractionPoint => interactionPoint;

    public bool CanInteract(PlayerInteraction player) =>
        isActiveAndEnabled && player.Scenario != null && player.Scenario.CanOpenRefrigerator;

    public string GetPrompt(PlayerInteraction player) => "E — Открыть холодильник";

    public void Interact(PlayerInteraction player)
    {
        if (!CanInteract(player))
            return;

        scenario = player.Scenario;
        scenario.OpenRefrigerator();
        smoke = gameObject.AddComponent<CookingEffects>();
        smoke.BeginSmoke(interactionPoint, smokeMaterial, smokeColor, smokeSizeMultiplier);
        smokeFading = false;
    }

    private void Update()
    {
        // Урок завершается только после новой успешной задержки C, а не самого нажатия.
        if (smoke == null || smokeFading || scenario == null || !scenario.CookingUnlocked)
            return;

        smoke.FadeSmoke();
        smokeFading = true;
    }

    private void OnDisable()
    {
        if (smoke != null)
            smoke.StopCooking();
    }
}
