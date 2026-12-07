using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Хранит состояние одной попытки и разрешает события уровня.</summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class LevelAttempt : MonoBehaviour
{
    /// <summary>Состояние попытки, которое использует игровой интерфейс.</summary>
    public enum AttemptState
    {
        Playing,
        Paused,
        Lost,
        Won,
        Loading,
    }

    // Порядок значений задаёт приоритет запросов одного кадра.
    private enum FrameRequest
    {
        None,
        Pause,
        ExitReached,
        PlayerCaught,
    }

    [SerializeField]
    private MonoBehaviour monster;

    [SerializeField]
    private LevelExitTrigger exitTrigger;

    [SerializeField]
    private PlayerInputReader playerInput;

    private InputAction cancelAction;
    private bool gameplaySuspended;
    private float previousTimeScale;
    private bool previousAudioPause;
    private FrameRequest pendingRequest;
    private bool scriptedTransition;

    /// <summary>Не позволяет паузе или исходу прервать сценовую смену этажа.</summary>
    public void SetScriptedTransition(bool active) => scriptedTransition = active;

    /// <summary>Текущее состояние попытки.</summary>
    public AttemptState State { get; private set; } = AttemptState.Playing;

    /// <summary>Передаёт новое состояние после перехода.</summary>
    public event Action<AttemptState> StateChanged;

    private bool CanLeaveAttempt =>
        isActiveAndEnabled
        && State is (AttemptState.Paused or AttemptState.Lost or AttemptState.Won);

    /// <summary>Запрашивает паузу с учётом исхода текущего кадра.</summary>
    public void RequestPause()
    {
        QueueRequest(FrameRequest.Pause);
    }

    /// <summary>Продолжает попытку из состояния паузы.</summary>
    public void Resume()
    {
        if (isActiveAndEnabled && State == AttemptState.Paused)
            SetState(AttemptState.Playing);
    }

    /// <summary>Перезагружает уровень из паузы или после исхода.</summary>
    public void Restart()
    {
        if (!CanLeaveAttempt)
            return;

        string scenePath = gameObject.scene.path;
        AttemptState previousState = State;
        SetState(AttemptState.Loading);
        if (AnomalyTransition.TryRestartPreloaded(scenePath))
            return;

        string failureReason;
        try
        {
            if (SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single) != null)
                return;

            failureReason = "Unity did not start the scene load.";
        }
        catch (ArgumentException exception)
        {
            failureReason = exception.Message;
        }

        SetState(previousState);
        Debug.LogError($"Could not restart scene '{scenePath}'. {failureReason}", this);
    }

    /// <summary>Завершает приложение из паузы или после исхода попытки.</summary>
    public void RequestQuit()
    {
        if (CanLeaveAttempt)
            Application.Quit();
    }

    private void OnEnable()
    {
        if (monster is IPlayerCatchSource catchSource)
            catchSource.PlayerCaught += HandlePlayerCaught;
        if (exitTrigger != null)
            exitTrigger.PlayerEntered += HandleExitReached;

        cancelAction = InputSystem.actions?.FindAction("UI/Cancel");
        if (cancelAction != null)
            cancelAction.performed += HandleCancel;

        SetGameplaySuspended(State != AttemptState.Playing);
    }

    private void OnDisable()
    {
        if (monster is IPlayerCatchSource catchSource)
            catchSource.PlayerCaught -= HandlePlayerCaught;
        if (exitTrigger != null)
            exitTrigger.PlayerEntered -= HandleExitReached;

        if (cancelAction != null)
            cancelAction.performed -= HandleCancel;

        pendingRequest = FrameRequest.None;
        SetGameplaySuspended(false);
    }

    private void HandleCancel(InputAction.CallbackContext context)
    {
        if (scriptedTransition)
            return;
        if (State == AttemptState.Paused)
            Resume();
        else
            RequestPause();
    }

    private void HandlePlayerCaught()
    {
        QueueRequest(FrameRequest.PlayerCaught);
    }

    private void HandleExitReached()
    {
        QueueRequest(FrameRequest.ExitReached);
    }

    private void QueueRequest(FrameRequest request)
    {
        if (
            !scriptedTransition
            && isActiveAndEnabled
            && State == AttemptState.Playing
            && request > pendingRequest
        )
            pendingRequest = request;
    }

    private void LateUpdate()
    {
        if (pendingRequest == FrameRequest.None)
            return;

        // К этому моменту обработаны вход в триггер и проверка поимки монстром.
        AttemptState nextState = pendingRequest switch
        {
            FrameRequest.PlayerCaught => AttemptState.Lost,
            FrameRequest.ExitReached => AttemptState.Won,
            _ => AttemptState.Paused,
        };
        pendingRequest = FrameRequest.None;
        SetState(nextState);
    }

    private void SetState(AttemptState state)
    {
        State = state;
        SetGameplaySuspended(state != AttemptState.Playing);
        StateChanged?.Invoke(state);
    }

    private void SetGameplaySuspended(bool suspended)
    {
        if (gameplaySuspended == suspended)
            return;

        gameplaySuspended = suspended;
        if (suspended)
        {
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            if (playerInput != null)
                playerInput.SetGameplayInputEnabled(false);

            Time.timeScale = 0f;
            AudioListener.pause = true;
        }
        else
        {
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            if (playerInput != null)
                playerInput.SetGameplayInputEnabled(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
