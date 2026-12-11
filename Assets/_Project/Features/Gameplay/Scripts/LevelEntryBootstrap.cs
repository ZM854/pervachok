using System.Collections.Generic;
using UnityEngine;

/// <summary>Подключает сценовые взаимодействия и восстанавливает вход из спокойной кухни.</summary>
[DefaultExecutionOrder(-50)]
public sealed class LevelEntryBootstrap : MonoBehaviour
{
    [SerializeField]
    private bool anomalous;

    [SerializeField]
    private PlayerInputReader player;

    [SerializeField]
    private ThirdPersonCamera playerCamera;

    [SerializeField]
    private Transform kitchenAnchor;

    [SerializeField]
    private ObjectiveNotebook notebook;

    [SerializeField]
    private DormitoryIntroScenario scenario;

    private void Start()
    {
        bool returning = !anomalous && DormitoryStoryCheckpoint.Returning;
        CookingInventory items = player.GetComponent<CookingInventory>();
        PlayerInteraction selector = player.GetComponent<PlayerInteraction>();
        List<IInteractable> targets = new();
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is IInteractable target)
                    targets.Add(target);
                if (returning && behaviour is CookingPickup)
                    behaviour.gameObject.SetActive(false);
                if (behaviour is TelevisionInteractionPrompt or ElevatorInteractionPrompt)
                    behaviour.enabled = false;
            }
        }
        PlayerTelevisionInteraction tv = player.GetComponent<PlayerTelevisionInteraction>();
        if (tv != null)
            targets.AddRange(tv.GetInteractionTargets());
        PlayerElevatorInteraction elevator = player.GetComponent<PlayerElevatorInteraction>();
        if (elevator != null)
            targets.AddRange(elevator.GetInteractionTargets());
        selector.Initialize(scenario, targets);
        if (!anomalous && !returning)
            DormitoryStoryCheckpoint.Clear();
        if (returning || (anomalous && DormitoryStoryCheckpoint.Active))
            items.RestorePrepared(DormitoryStoryCheckpoint.WithWater);
        if (anomalous && DormitoryStoryCheckpoint.Active)
        {
            player
                .GetComponent<PlayerMovement>()
                .Teleport(
                    kitchenAnchor.TransformPoint(DormitoryStoryCheckpoint.LocalPosition),
                    kitchenAnchor.rotation * DormitoryStoryCheckpoint.LocalRotation
                );
            playerCamera.SetViewAngles(
                kitchenAnchor.eulerAngles.y + DormitoryStoryCheckpoint.LocalCameraYaw,
                DormitoryStoryCheckpoint.Pitch
            );
            player
                .GetComponent<PlayerStamina>()
                .Restore(
                    DormitoryStoryCheckpoint.Stamina,
                    DormitoryStoryCheckpoint.RequiresSprintPress
                );
            player
                .GetComponent<PlayerBreathHold>()
                .Restore(DormitoryStoryCheckpoint.Breath, DormitoryStoryCheckpoint.BreathCooldown);
        }
        notebook.Initialize(player, selector, items, anomalous, returning);
        if (anomalous || returning)
        {
            notebook.ShowNotebook();
            notebook.Say(
                returning
                    ? "Фух, что это было?.. Интересно, а сосиска вернулась?"
                    : "Куда всё исчезло?.. Нужно найти выход."
            );
        }
        AnomalyTransition.NotifyEntryReady(gameObject.scene.path, player, kitchenAnchor);
    }
}
