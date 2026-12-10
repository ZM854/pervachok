using System.Collections;
using UnityEngine;

/// <summary>Координирует вступление, готовку и однократное начало аномалии.</summary>
public sealed class DormitoryIntroScenario : MonoBehaviour
{
    [SerializeField]
    private PlayerInputReader player;

    [SerializeField]
    private ThirdPersonCamera playerCamera;

    [SerializeField]
    private Transform kitchenAnchor;

    [SerializeField]
    private ObjectiveNotebook notebook;

    [SerializeField]
    private AudioClip corridorNoise;

    [SerializeField]
    private string anomalyScene = "Assets/_Project/Levels/Level01.unity";

    [SerializeField]
    private Light[] flickerLights;
    public bool AnomalyStarted { get; private set; }
    private PlayerInteraction interaction;

    private IEnumerator Start()
    {
        if (DormitoryStoryCheckpoint.Returning)
            yield break;

        interaction = player.GetComponent<PlayerInteraction>();
        interaction.InteractionEnabled = false;
        yield return notebook.Type("Пора бы приготовить покушать…", 2f);
        notebook.ShowNotebook();
        interaction.InteractionEnabled = true;
    }

    public void Say(string message) => notebook.Say(message);

    public void CancelAnomaly()
    {
        AnomalyStarted = false;
        interaction.InteractionEnabled = true;
    }

    public void PreloadAnomaly() => AnomalyTransition.Prepare(anomalyScene);

    public void BeginAnomaly(CookingStation station)
    {
        if (AnomalyStarted)
            return;
        AnomalyStarted = true;
        interaction.InteractionEnabled = false;
        AnomalyTransition.Begin(
            this,
            player,
            playerCamera,
            kitchenAnchor,
            notebook,
            station,
            corridorNoise,
            flickerLights,
            anomalyScene
        );
    }
}
