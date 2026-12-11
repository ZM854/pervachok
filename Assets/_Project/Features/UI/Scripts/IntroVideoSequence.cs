using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>Показывает вступительную кассету и обрабатывает удержание пробела.</summary>
[RequireComponent(typeof(VideoPlayer), typeof(AudioSource))]
public sealed class IntroVideoSequence : MonoBehaviour
{
    private const float PreparationTimeout = 8f;
    private const float SkipDuration = 2f;
    private const float HintDuration = 3f;

    private VideoPlayer player;
    private AudioSource sound;
    private RawImage picture;
    private AspectRatioFitter aspect;
    private GameObject hint;
    private RectTransform progress;
    private RenderTexture frames;
    private float prepareUntil;
    private float hintUntil = float.NegativeInfinity;
    private float? holdStarted;
    private bool focused;
    private int firstFrame = -1;

    public bool HasPicture => firstFrame >= 0;
    public bool IsFinished { get; private set; }

    /// <summary>Создаёт полноэкранный проигрыватель поверх меню.</summary>
    public static IntroVideoSequence Create(TMP_FontAsset font)
    {
        Canvas canvas = ObjectiveNotebook.CreateCanvas("Intro VHS", null, 500);
        canvas.enabled = false;
        IntroVideoSequence sequence = canvas.gameObject.AddComponent<IntroVideoSequence>();
        sequence.Initialize(font);
        return sequence;
    }

    private void Initialize(TMP_FontAsset font)
    {
        player = GetComponent<VideoPlayer>();
        sound = GetComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        player.playOnAwake = false;
        player.isLooping = false;
        player.source = VideoSource.Url;
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, sound);
        player.sendFrameReadyEvents = true;

        Transform canvas = transform;
        Image backing = ObjectiveNotebook.Panel(
            "Black Background",
            canvas,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            Color.black
        );
        RectTransform backdrop = backing.rectTransform;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

        GameObject screen = new(
            "Video",
            typeof(RectTransform),
            typeof(RawImage),
            typeof(AspectRatioFitter)
        );
        screen.transform.SetParent(canvas, false);
        picture = screen.GetComponent<RawImage>();
        picture.enabled = false;
        picture.raycastTarget = false;
        aspect = screen.GetComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        Image panel = ObjectiveNotebook.Panel(
            "Skip Hint",
            canvas,
            new Vector2(0.5f, 0f),
            new Vector2(0f, 65f),
            new Vector2(650f, 56f),
            new Color(0f, 0f, 0f, 0.82f)
        );
        hint = panel.gameObject;
        GameObject labelObject = new("Instruction", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(panel.transform, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(8f, 5f);
        label.rectTransform.offsetMax = new Vector2(-8f, 0f);
        label.font = font;
        label.fontSize = 25f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = "Удерживай пробел 2 секунды, чтобы пропустить";
        progress = ObjectiveNotebook
            .Panel(
                "Hold Progress",
                panel.transform,
                new Vector2(0f, 0f),
                Vector2.zero,
                new Vector2(650f, 3f),
                Color.white
            )
            .rectTransform;
        progress.pivot = Vector2.zero;
        hint.SetActive(false);
    }

    /// <summary>Готовит локальный файл, пока меню затемняется.</summary>
    public void Prepare()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Video", "IntroVhs.mp4");
        if (!File.Exists(path))
        {
            Fail("Файл вступительного видео отсутствует.");
            return;
        }

        focused = Application.isFocused;
        player.url = path;
        player.errorReceived += HandleError;
        player.loopPointReached += HandleEnd;
        player.frameReady += HandleFirstFrame;
        prepareUntil = Time.realtimeSinceStartup + PreparationTimeout;
        player.Prepare();
    }

    /// <summary>Запускает видео и удерживает затемнение до первого готового кадра.</summary>
    public IEnumerator PlayToFirstFrame()
    {
        GetComponent<Canvas>().enabled = true;
        while (!IsFinished && !player.isPrepared && Time.realtimeSinceStartup < prepareUntil)
            yield return null;

        if (IsFinished)
            yield break;
        if (!player.isPrepared || player.width == 0 || player.height == 0)
        {
            Fail("Видео не подготовилось к воспроизведению.");
            yield break;
        }

        aspect.aspectRatio = (float)player.width / player.height;
        frames = new RenderTexture((int)player.width, (int)player.height, 0);
        frames.Create();
        picture.texture = frames;
        player.targetTexture = frames;
        player.Play();

        float frameDeadline = Time.realtimeSinceStartup + PreparationTimeout;
        while (!IsFinished && !HasPicture && Time.realtimeSinceStartup < frameDeadline)
            yield return null;
        if (!IsFinished && !HasPicture)
            Fail("Проигрыватель не показал первый кадр.");
    }

    private void HandleFirstFrame(VideoPlayer source, long frame)
    {
        if (frames == null)
            return;

        firstFrame = Time.frameCount;
        picture.enabled = true;
        source.sendFrameReadyEvents = false;
        source.frameReady -= HandleFirstFrame;
    }

    private void Update()
    {
        if (IsFinished || !focused || !HasPicture || Time.frameCount <= firstFrame)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            holdStarted = null;
            hint.SetActive(false);
            return;
        }

        float now = Time.unscaledTime;
        // Любая новая клавиша срабатывает и при удержании другой клавиши.
        foreach (var key in keyboard.allKeys)
        {
            if (!key.wasPressedThisFrame)
                continue;
            hintUntil = now + HintDuration;
            break;
        }

        if (!keyboard.spaceKey.isPressed)
            holdStarted = null;
        else if (keyboard.spaceKey.wasPressedThisFrame)
            holdStarted = now;

        float held = holdStarted.HasValue ? now - holdStarted.Value : 0f;
        if (held >= SkipDuration)
        {
            Finish();
            return;
        }

        hint.SetActive(now < hintUntil || holdStarted.HasValue);
        progress.localScale = new Vector3(held / SkipDuration, 1f, 1f);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
        holdStarted = null;
    }

    private void HandleEnd(VideoPlayer source) => Finish();

    private void HandleError(VideoPlayer source, string reason) => Fail(reason);

    private void Fail(string reason)
    {
        Debug.LogWarning($"Вступительное видео пропущено. {reason}", this);
        Finish();
    }

    private void Finish()
    {
        IsFinished = true;
        hint.SetActive(false);
    }

    private void OnDestroy()
    {
        if (player != null)
        {
            player.errorReceived -= HandleError;
            player.loopPointReached -= HandleEnd;
            player.frameReady -= HandleFirstFrame;
            player.Stop();
            player.targetTexture = null;
        }
        if (frames != null)
        {
            frames.Release();
            Destroy(frames);
        }
    }
}
