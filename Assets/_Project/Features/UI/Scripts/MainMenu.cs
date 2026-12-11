using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Обрабатывает команды стартового меню и показывает состояние загрузки уровня.</summary>
[DisallowMultipleComponent]
public sealed class MainMenu : MonoBehaviour
{
    private const float FadeDuration = 0.4f;

    [SerializeField]
    private string levelScenePath;

    [SerializeField]
    private Button startButton;

    [SerializeField]
    private Button quitButton;

    [SerializeField]
    private TMP_Text statusText;

    private bool isLoading;

    private void OnEnable()
    {
        ApplyCursorVisibility();

        startButton.onClick.AddListener(StartGame);
        quitButton.onClick.AddListener(QuitGame);
    }

    private void OnDisable()
    {
        startButton.onClick.RemoveListener(StartGame);
        quitButton.onClick.RemoveListener(QuitGame);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            ApplyCursorVisibility();
    }

    private void ApplyCursorVisibility()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = !isLoading;
    }

    private void StartGame()
    {
        if (isLoading)
            return;

        isLoading = true;
        ApplyCursorVisibility();
        DormitoryStoryCheckpoint.Clear();
        startButton.interactable = false;
        quitButton.interactable = false;
        StartCoroutine(StartWithIntro());
    }

    private IEnumerator StartWithIntro()
    {
        StoryScreenFade fade = StoryScreenFade.Create(null, 0f);
        IntroVideoSequence intro = IntroVideoSequence.Create(statusText.font);
        intro.Prepare();
        yield return fade.FadeTo(1f, FadeDuration);
        yield return intro.PlayToFirstFrame();
        if (intro.HasPicture && !intro.IsFinished)
        {
            yield return fade.FadeTo(0f, FadeDuration);
            yield return new WaitUntil(() => intro.IsFinished);
            yield return fade.FadeTo(1f, FadeDuration);
        }
        Destroy(intro.gameObject);

        string failure = "Unity did not start the scene load.";
        AsyncOperation load = null;
        try
        {
            load = SceneManager.LoadSceneAsync(levelScenePath, LoadSceneMode.Single);
        }
        catch (ArgumentException exception)
        {
            failure = exception.Message;
        }
        if (load != null)
        {
            fade.RevealAfterLoad(load, FadeDuration);
            yield break;
        }

        yield return fade.FadeTo(0f, FadeDuration);
        Destroy(fade.gameObject);
        RestoreMenuAfterLoadFailure(failure);
    }

    private void RestoreMenuAfterLoadFailure(string reason)
    {
        isLoading = false;
        ApplyCursorVisibility();
        startButton.interactable = true;
        quitButton.interactable = true;
        startButton.Select();
        statusText.text = "Не удалось загрузить уровень";
        Debug.LogError($"Could not load scene '{levelScenePath}'. {reason}", this);
    }

    private static void QuitGame()
    {
        Application.Quit();
    }
}
