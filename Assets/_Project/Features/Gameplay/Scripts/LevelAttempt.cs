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
        Caught,
    }

    // Порядок значений задаёт приоритет запросов одного кадра.
    private enum FrameRequest
    {
        None,
        Pause,
        StoryTransition,
        ExitReached,
        PlayerCaught,
    }

    [SerializeField]
    private MonoBehaviour monster;

    [SerializeField]
    private LevelExitTrigger exitTrigger;

    [SerializeField]
    private PlayerInputReader playerInput;

    [SerializeField]
    private MonsterScareSequence monsterScare;

    private InputAction cancelAction;
    private bool gameplaySuspended;
    private float previousTimeScale;
    private bool previousAudioPause;
    private FrameRequest pendingRequest;
    private Action pendingStoryTransition;
    private bool scriptedTransition;

    /// <summary>Не позволяет паузе или исходу прервать сценовую смену этажа.</summary>
    public void SetScriptedTransition(bool active) => scriptedTransition = active;

    /// <summary>Откладывает сюжетное действие до проверки поимки в этом же кадре.</summary>
    public bool TryQueueStoryTransition(Action begin)
    {
        if (begin == null || !QueueRequest(FrameRequest.StoryTransition))
            return false;

        pendingStoryTransition = begin;
        return true;
    }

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
        ApplyCursorVisibility();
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
        pendingStoryTransition = null;
        if (monsterScare != null)
            monsterScare.Clear();
        SetGameplaySuspended(false);
        if (gameObject.scene == SceneManager.GetActiveScene())
            Cursor.visible = true;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            ApplyCursorVisibility();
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

    private bool QueueRequest(FrameRequest request)
    {
        if (
            scriptedTransition
            || !isActiveAndEnabled
            || State != AttemptState.Playing
            || request <= pendingRequest
        )
            return false;

        pendingRequest = request;
        return true;
    }

    private void LateUpdate()
    {
        if (State == AttemptState.Caught)
        {
            if (monsterScare != null && monsterScare.IsPlaying)
                return;
            if (monsterScare != null)
                monsterScare.HoldFinalFrame();
            SetState(AttemptState.Lost);
            return;
        }

        if (pendingRequest == FrameRequest.None)
            return;

        // К этому моменту обработаны вход в триггер и проверка поимки монстром.
        FrameRequest request = pendingRequest;
        Action storyTransition = pendingStoryTransition;
        pendingRequest = FrameRequest.None;
        pendingStoryTransition = null;
        if (request == FrameRequest.StoryTransition)
        {
            storyTransition?.Invoke();
            return;
        }

        AttemptState nextState = request switch
        {
            FrameRequest.PlayerCaught => monsterScare != null && monsterScare.TryBegin()
                ? AttemptState.Caught
                : AttemptState.Lost,
            FrameRequest.ExitReached => AttemptState.Won,
            _ => AttemptState.Paused,
        };
        SetState(nextState);
    }

    private void SetState(AttemptState state)
    {
        State = state;
        SetGameplaySuspended(state != AttemptState.Playing);
        ApplyCursorVisibility();
        StateChanged?.Invoke(state);
    }

    private void ApplyCursorVisibility()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = CanLeaveAttempt;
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
    }
}
