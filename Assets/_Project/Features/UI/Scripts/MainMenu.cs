using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Обрабатывает команды стартового меню и показывает состояние загрузки уровня.</summary>
[DisallowMultipleComponent]
public sealed class MainMenu : MonoBehaviour
{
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
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        startButton.onClick.AddListener(StartGame);
        quitButton.onClick.AddListener(QuitGame);
    }

    private void OnDisable()
    {
        startButton.onClick.RemoveListener(StartGame);
        quitButton.onClick.RemoveListener(QuitGame);
    }

    private void StartGame()
    {
        if (isLoading)
            return;

        isLoading = true;
        DormitoryStoryCheckpoint.Clear();
        startButton.interactable = false;
        quitButton.interactable = false;
        statusText.text = "Загрузка…";

        try
        {
            if (SceneManager.LoadSceneAsync(levelScenePath, LoadSceneMode.Single) != null)
                return;
        }
        catch (ArgumentException exception)
        {
            RestoreMenuAfterLoadFailure(exception.Message);
            return;
        }

        RestoreMenuAfterLoadFailure("Unity did not start the scene load.");
    }

    private void RestoreMenuAfterLoadFailure(string reason)
    {
        isLoading = false;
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
