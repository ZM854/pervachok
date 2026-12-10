using UnityEngine;

/// <summary>Координирует поиск еды, урок задержки дыхания, готовку и начало аномалии.</summary>
public sealed class DormitoryIntroScenario : MonoBehaviour
{
    private enum IntroStage
    {
        CheckRefrigerator,
        BreathLesson,
        Cook,
    }

    private const string HoldBreathHint = "Фу, еда протухла! Зажми C, чтобы задержать дыхание";
    private const string ReleaseBreathHint = "Фу, еда протухла! Отпусти C и зажми снова";
    private const string RecoverBreathHint = "Фу, еда протухла! Дождись восстановления дыхания";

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
    private PlayerMovement movement;
    private PlayerBreathHold breathHold;
    private IntroStage stage;
    private int refrigeratorOpenedFrame;

    public bool CanOpenRefrigerator =>
        isActiveAndEnabled
        && stage == IntroStage.CheckRefrigerator
        && !DormitoryStoryCheckpoint.Returning;

    public bool CookingUnlocked => stage == IntroStage.Cook;

    private void Start()
    {
        if (DormitoryStoryCheckpoint.Returning)
            return;

        interaction = player.GetComponent<PlayerInteraction>();
        movement = player.GetComponent<PlayerMovement>();
        breathHold = player.GetComponent<PlayerBreathHold>();
        notebook.ShowNotebook();
        notebook.Say("Что-то кушать хочется... Может, в холодильнике осталось что-нибудь готовое?");
    }

    /// <summary>Запускает урок один раз при открытии холодильника во вступлении.</summary>
    public void OpenRefrigerator()
    {
        if (!CanOpenRefrigerator)
            return;

        stage = IntroStage.BreathLesson;
        refrigeratorOpenedFrame = Time.frameCount;
        movement.SetMovementAllowed(false);
        interaction.InteractionEnabled = false;
        notebook.SetTutorialPrompt(HoldBreathHint);
    }

    private void LateUpdate()
    {
        if (stage != IntroStage.BreathLesson || Time.timeScale <= 0f)
            return;

        // Урок подтверждает новая задержка дыхания после появления подсказки.
        if (
            Time.frameCount > refrigeratorOpenedFrame
            && player.HoldBreathPressed
            && breathHold.IsHoldingBreath
        )
        {
            stage = IntroStage.Cook;
            movement.SetMovementAllowed(true);
            interaction.InteractionEnabled = true;
            notebook.ShowCookingTasks();
            notebook.Say("Придётся готовить самому.");
            return;
        }

        string hint =
            breathHold.IsHoldingBreath ? ReleaseBreathHint
            : !breathHold.IsReady ? RecoverBreathHint
            : player.HoldBreathHeld ? ReleaseBreathHint
            : HoldBreathHint;
        notebook.SetTutorialPrompt(hint);
    }

    private void OnDisable()
    {
        if (stage != IntroStage.BreathLesson)
            return;

        stage = IntroStage.CheckRefrigerator;
        if (movement != null)
            movement.SetMovementAllowed(true);
        if (interaction != null)
            interaction.InteractionEnabled = true;
        if (notebook != null)
            notebook.SetTutorialPrompt(null);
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
        if (!CookingUnlocked || AnomalyStarted)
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
