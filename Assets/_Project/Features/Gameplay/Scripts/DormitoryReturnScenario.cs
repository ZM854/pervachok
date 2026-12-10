using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Встречает игрока после поездки и завершает первый уровень после еды.</summary>
public sealed class DormitoryReturnScenario : MonoBehaviour
{
    [SerializeField]
    private ElevatorDoors arrivalDoors;

    [SerializeField]
    private Transform arrivalSpawn;

    [SerializeField]
    private PlayerInputReader player;

    [SerializeField]
    private ThirdPersonCamera playerCamera;

    [SerializeField]
    private CookingStation stove;

    [SerializeField]
    private LevelAttempt attempt;

    [SerializeField]
    private AudioSource eatingAudio;

    [SerializeField]
    private string menuScene = "Assets/_Project/Levels/MainMenu.unity";

    private CookingInventory inventory;
    private bool busy;

    private IEnumerator Start()
    {
        if (!DormitoryStoryCheckpoint.Returning)
            yield break;

        inventory = player.GetComponent<CookingInventory>();
        stove.RestoreMeal(DormitoryStoryCheckpoint.WithWater, FinishMeal);
        SetBusy(true);
        if (DormitoryStoryCheckpoint.ElevatorPose is { } pose)
        {
            StoryScreenFade fade = StoryScreenFade.Create(transform, 1f);
            Transform cabinFrame = arrivalDoors.transform;
            player
                .GetComponent<PlayerMovement>()
                .Teleport(
                    cabinFrame.TransformPoint(pose.Position),
                    cabinFrame.rotation * pose.Rotation
                );
            playerCamera.SetViewAngles(cabinFrame.eulerAngles.y + pose.CameraYaw, pose.CameraPitch);
            DormitoryStoryCheckpoint.ElevatorPose = null;
            yield return fade.FadeTo(0f, 0.42f);
            Destroy(fade.gameObject);
        }
        else
        {
            player
                .GetComponent<PlayerMovement>()
                .Teleport(arrivalSpawn.position, arrivalSpawn.rotation);
            playerCamera.SetViewAngles(arrivalSpawn.eulerAngles.y, 15f);
        }
        if (arrivalDoors.TryOpen())
            yield return new WaitUntil(() => arrivalDoors.IsOpen);
        SetBusy(false);
    }

    private void FinishMeal()
    {
        if (!busy)
            attempt.TryQueueStoryTransition(() => StartCoroutine(EatAndLeave()));
    }

    private IEnumerator EatAndLeave()
    {
        SetBusy(true);
        if (!inventory.MealEaten)
        {
            inventory.EatMeal();
            stove.ShowEatenMeal();
            if (eatingAudio.clip != null)
            {
                eatingAudio.Play();
                yield return new WaitForSeconds(Mathf.Max(0.7f, eatingAudio.clip.length));
            }
        }

        StoryScreenFade fade = StoryScreenFade.Create(transform, 0f);
        yield return fade.FadeTo(1f, 0.65f);
        yield return null;
        AsyncOperation load = TryLoadMenu();
        if (load != null)
        {
            DormitoryStoryCheckpoint.Clear();
            fade.RevealAfterLoad(load, 0.48f);
            yield break;
        }
        yield return fade.FadeTo(0f, 0.45f);
        Destroy(fade.gameObject);
        SetBusy(false);
    }

    private AsyncOperation TryLoadMenu()
    {
        try
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(menuScene, LoadSceneMode.Single);
            if (load != null)
                return load;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(exception.Message, this);
        }

        Debug.LogError($"Не удалось загрузить главное меню: {menuScene}.", this);
        return null;
    }

    private void SetBusy(bool active)
    {
        busy = active;
        if (attempt != null)
            attempt.SetScriptedTransition(active);
        if (player != null)
            player.SetGameplayInputEnabled(!active);
    }

    private void OnDisable() => SetBusy(false);
}
