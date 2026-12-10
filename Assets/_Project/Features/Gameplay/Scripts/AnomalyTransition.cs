using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Предзагружает аномальный этаж и скрывает смену сцен погасшим кадром и непрерывным звуком.</summary>
public sealed class AnomalyTransition : MonoBehaviour
{
    private static AnomalyTransition instance;
    private AsyncOperation loading;
    private string destination;
    private Image blackout;
    private AudioSource sound;
    private PlayerInputReader enteredPlayer;
    private bool running;
    private bool entryReady;
    private string loadError;

    public static void Prepare(string scenePath)
    {
        if (instance != null)
            return;
        GameObject root = new("Anomaly Transition");
        instance = root.AddComponent<AnomalyTransition>();
        DontDestroyOnLoad(root);
        instance.destination = scenePath;
        instance.StartPreload();
    }

    private void StartPreload()
    {
        try
        {
            loading = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
            if (loading != null)
                loading.allowSceneActivation = false;
            else
                loadError = "Не удалось начать загрузку аномального этажа.";
        }
        catch (ArgumentException exception)
        {
            loadError = exception.Message;
            Debug.LogError(loadError, this);
        }
    }

    private void CreateOverlay()
    {
        if (blackout != null)
            return;
        Canvas canvas = ObjectiveNotebook.CreateCanvas("Transition Overlay", transform, 1000);
        blackout = ObjectiveNotebook.Panel(
            "Blackout",
            canvas.transform,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            new Color(0, 0, 0, 0)
        );
        RectTransform rect = blackout.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 1f;
        sound.minDistance = 3f;
        sound.maxDistance = 22f;
        sound.rolloffMode = AudioRolloffMode.Linear;
        sound.ignoreListenerPause = true;
        sound.volume = 0.7f;
    }

    public static void Begin(
        DormitoryIntroScenario scenario,
        PlayerInputReader player,
        ThirdPersonCamera camera,
        Transform anchor,
        ObjectiveNotebook notebook,
        CookingStation station,
        AudioClip noise,
        Light[] lights,
        string scenePath
    )
    {
        Prepare(scenePath);
        if (instance.running)
            return;
        instance.running = true;
        instance.StartCoroutine(
            instance.Change(scenario, player, camera, anchor, notebook, station, noise, lights)
        );
    }

    private IEnumerator Change(
        DormitoryIntroScenario scenario,
        PlayerInputReader player,
        ThirdPersonCamera camera,
        Transform anchor,
        ObjectiveNotebook notebook,
        CookingStation station,
        AudioClip noise,
        Light[] lights
    )
    {
        CreateOverlay();
        if (loading == null)
        {
            notebook.Say("Не удалось перейти на следующий этаж. " + loadError);
            scenario.CancelAnomaly();
            Destroy(gameObject);
            yield break;
        }
        LevelAttempt attempt = scenario.GetComponent<LevelAttempt>();
        if (attempt != null)
            attempt.SetScriptedTransition(true);
        DormitoryStoryCheckpoint.Active = true;
        DormitoryStoryCheckpoint.WithWater = player.GetComponent<CookingInventory>().HasWater;
        DormitoryStoryCheckpoint.NotebookVisible = notebook.Visible;
        DormitoryStoryCheckpoint.LocalPosition = anchor.InverseTransformPoint(
            player.transform.position
        );
        DormitoryStoryCheckpoint.LocalRotation =
            Quaternion.Inverse(anchor.rotation) * player.transform.rotation;
        DormitoryStoryCheckpoint.LocalCameraYaw = Mathf.DeltaAngle(
            anchor.eulerAngles.y,
            camera.Yaw
        );
        DormitoryStoryCheckpoint.Pitch = camera.Pitch;
        PlayerStamina stamina = player.GetComponent<PlayerStamina>();
        PlayerBreathHold breath = player.GetComponent<PlayerBreathHold>();
        DormitoryStoryCheckpoint.Stamina = stamina.CurrentStamina;
        DormitoryStoryCheckpoint.RequiresSprintPress = stamina.RequiresNewSprintPress;
        DormitoryStoryCheckpoint.Breath = breath.AvailableHoldTime;
        DormitoryStoryCheckpoint.BreathCooldown = breath.RemainingCooldownTime;
        player.SetGameplayInputEnabled(false);
        player.GetComponent<PlayerMovement>().enabled = false;
        camera.enabled = false;
        // Южный выход общего префаба кухни ведёт в коридор на обоих этажах.
        transform.position = anchor.TransformPoint(new Vector3(0, 1.2f, -6.5f));
        if (noise != null)
            sound.PlayOneShot(noise);
        notebook.Say("Что это было?..", 5f);
        bool[] enabled = new bool[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            enabled[i] = lights[i] != null && lights[i].enabled;
        for (int flash = 0; flash < 8; flash++)
        {
            bool lit = flash % 2 != 0;
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null)
                    lights[i].enabled = lit && enabled[i];
            blackout.color = new Color(0, 0, 0, lit ? 0f : 0.82f);
            if (flash == 2)
                station.RemoveMeal();
            yield return new WaitForSecondsRealtime(flash % 3 == 0 ? 0.22f : 0.12f);
        }
        blackout.color = Color.black;
        while (loading.progress < 0.9f)
            yield return null;
        entryReady = false;
        loading.allowSceneActivation = true;
        while (!loading.isDone || !entryReady)
            yield return null;
        yield return null;
        yield return FadeIn();
        if (enteredPlayer != null)
            enteredPlayer.SetGameplayInputEnabled(true);
        Destroy(gameObject);
    }

    /// <summary>Новая сцена сигнализирует о восстановлении игрока до открытия кадра.</summary>
    public static void NotifyEntryReady(string path, PlayerInputReader player, Transform kitchen)
    {
        if (instance == null || !instance.running)
            return;
        instance.enteredPlayer = player;
        instance.transform.position = kitchen.TransformPoint(new Vector3(0, 1.2f, -6.5f));
        instance.entryReady = true;
        player.SetGameplayInputEnabled(false);
    }

    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < 0.65f)
        {
            elapsed += Time.unscaledDeltaTime;
            blackout.color = new Color(0, 0, 0, 1f - Mathf.Clamp01(elapsed / 0.65f));
            yield return null;
        }
    }

    /// <summary>Снимает барьер предзагрузки при рестарте вступления из меню паузы.</summary>
    public static bool TryRestartPreloaded(string scenePath)
    {
        if (instance == null || instance.loading == null || instance.running)
            return false;
        instance.running = true;
        instance.StartCoroutine(instance.CancelAndRestart(scenePath));
        return true;
    }

    private IEnumerator CancelAndRestart(string scenePath)
    {
        CreateOverlay();
        blackout.color = Color.black;
        DormitoryStoryCheckpoint.Clear();
        loading.allowSceneActivation = true;
        while (!loading.isDone)
            yield return null;
        AsyncOperation restart = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        while (restart != null && !restart.isDone)
            yield return null;
        yield return null;
        yield return FadeIn();
        if (enteredPlayer != null)
            enteredPlayer.SetGameplayInputEnabled(true);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // Если объект уничтожен сторонней загрузкой, очередь Unity не должна остаться заблокированной.
        if (loading != null && !loading.isDone)
            loading.allowSceneActivation = true;
        if (instance == this)
            instance = null;
    }
}
