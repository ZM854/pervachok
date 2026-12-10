using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Показывает меню паузы и исхода на основе состояния попытки.</summary>
[DisallowMultipleComponent]
public sealed class LevelAttemptMenu : MonoBehaviour
{
    [SerializeField]
    private LevelAttempt attempt;

    [SerializeField]
    private EventSystem eventSystem;

    [SerializeField]
    private GameObject overlay;

    [SerializeField]
    private TMP_Text heading;

    [SerializeField]
    private Button resumeButton;

    [SerializeField]
    private Button restartButton;

    [SerializeField]
    private Button quitButton;

    [SerializeField]
    private Canvas gameplayHud;

    [SerializeField]
    private ObjectiveNotebook objectiveNotebook;

    private void OnEnable()
    {
        if (attempt == null)
            return;

        attempt.StateChanged += ShowState;
        resumeButton.onClick.AddListener(attempt.Resume);
        restartButton.onClick.AddListener(attempt.Restart);
        quitButton.onClick.AddListener(attempt.RequestQuit);
        ShowState(attempt.State);
    }

    private void OnDisable()
    {
        if (attempt == null)
            return;

        attempt.StateChanged -= ShowState;
        resumeButton.onClick.RemoveListener(attempt.Resume);
        restartButton.onClick.RemoveListener(attempt.Restart);
        quitButton.onClick.RemoveListener(attempt.RequestQuit);
        SetHudVisible(true);
    }

    private void ShowState(LevelAttempt.AttemptState state)
    {
        eventSystem.SetSelectedGameObject(null);
        bool caught = state == LevelAttempt.AttemptState.Caught;
        SetHudVisible(!caught);
        if (state == LevelAttempt.AttemptState.Playing || caught)
        {
            overlay.SetActive(false);
            return;
        }

        bool paused = state == LevelAttempt.AttemptState.Paused;
        bool loading = state == LevelAttempt.AttemptState.Loading;
        heading.text = state switch
        {
            LevelAttempt.AttemptState.Paused => "Пауза",
            LevelAttempt.AttemptState.Won => "Вы нашли выход",
            LevelAttempt.AttemptState.Lost => "Вас поймали",
            _ => "Загрузка…",
        };
        resumeButton.gameObject.SetActive(paused);
        restartButton.gameObject.SetActive(!loading);
        quitButton.gameObject.SetActive(!loading);
        overlay.SetActive(true);

        if (!loading)
        {
            Button firstButton = paused ? resumeButton : restartButton;
            eventSystem.SetSelectedGameObject(firstButton.gameObject);
        }
    }

    private void SetHudVisible(bool visible)
    {
        if (gameplayHud != null)
            gameplayHud.enabled = visible;
        if (objectiveNotebook != null)
            objectiveNotebook.SetPresentationVisible(visible);
    }
}
