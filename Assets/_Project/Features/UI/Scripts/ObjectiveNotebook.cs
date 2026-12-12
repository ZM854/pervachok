using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Показывает блокнот, единую подсказку E и постепенно появляющиеся мысли котёнка.</summary>
[RequireComponent(typeof(KittenSpeechAudio))]
public sealed class ObjectiveNotebook : MonoBehaviour
{
    [SerializeField]
    private TMP_FontAsset font;

    [SerializeField]
    private Sprite background;
    private PlayerInputReader input;
    private PlayerInteraction interaction;
    private CookingInventory inventory;
    private Canvas storyCanvas;
    private GameObject notebook;
    private TMP_Text[] rows;
    private TMP_Text narrative;
    private TMP_Text prompt;
    private Coroutine message;
    private bool available;
    private bool visible = true;
    private bool anomaly;
    private bool returning;
    private bool showCookingTasks;
    private string tutorialPrompt;
    private KittenSpeechAudio speechAudio;
    public TMP_FontAsset Font => font;
    public bool Visible => visible;

    private void Awake() => speechAudio = GetComponent<KittenSpeechAudio>();

    public void Initialize(
        PlayerInputReader reader,
        PlayerInteraction selector,
        CookingInventory items,
        bool anomalous,
        bool returned
    )
    {
        input = reader;
        interaction = selector;
        inventory = items;
        anomaly = anomalous;
        returning = returned;
        showCookingTasks = anomalous || returned;
        visible = anomalous ? DormitoryStoryCheckpoint.NotebookVisible : true;
        storyCanvas = CreateCanvas("Story UI", transform, 100);
        notebook = Panel(
            "Notebook",
            storyCanvas.transform,
            new Vector2(1, 1),
            new Vector2(-24, -24),
            new Vector2(360, 500),
            Color.white
        ).gameObject;
        RectTransform paper = (RectTransform)notebook.transform;
        paper.pivot = new Vector2(1, 1);
        Image paperImage = notebook.GetComponent<Image>();
        paperImage.sprite = background;
        paperImage.preserveAspect = true;
        if (background == null)
            paperImage.color = new Color(1f, 0.97f, 0.85f);
        Text(
            "Heading",
            paper,
            new Vector2(0, 1),
            new Vector2(210, -40),
            new Vector2(250, 40),
            27,
            "Мои дела",
            new Color(0.12f, 0.1f, 0.08f)
        );
        rows = new TMP_Text[5];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = Text(
                "Task " + i,
                paper,
                new Vector2(0, 1),
                new Vector2(210, -99 - i * 50),
                new Vector2(250, 44),
                21,
                "",
                new Color(0.15f, 0.13f, 0.1f)
            );
            rows[i].alignment = TextAlignmentOptions.Left;
        }
        Text(
            "Tab hint",
            paper,
            new Vector2(0, 1),
            new Vector2(210, -427),
            new Vector2(250, 40),
            16,
            "TAB — скрыть / показать",
            new Color(0.3f, 0.27f, 0.22f)
        );
        narrative = Text(
            "Thought",
            storyCanvas.transform,
            new Vector2(0.5f, 0),
            new Vector2(0, 65),
            new Vector2(1000, 70),
            28,
            "",
            Color.white
        );
        prompt = Text(
            "Interaction",
            storyCanvas.transform,
            new Vector2(0.5f, 0),
            new Vector2(0, 145),
            new Vector2(800, 44),
            24,
            "",
            Color.white
        );
        AddShadow(narrative);
        AddShadow(prompt);
        inventory.Changed += Refresh;
        Refresh();
        notebook.SetActive(false);
    }

    public void ShowNotebook()
    {
        available = true;
        notebook.SetActive(visible);
    }

    /// <summary>Показывает подсказку урока и соответствующую цель в блокноте.</summary>
    public void SetTutorialPrompt(string instruction)
    {
        bool goalChanged = (tutorialPrompt == null) != (instruction == null);
        tutorialPrompt = instruction;
        if (goalChanged && storyCanvas != null)
            Refresh();
    }

    /// <summary>Открывает задачи готовки с учётом уже найденных предметов.</summary>
    public void ShowCookingTasks()
    {
        showCookingTasks = true;
        tutorialPrompt = null;
        Refresh();
    }

    /// <summary>Скрывает весь сюжетный интерфейс на время крупного плана.</summary>
    public void SetPresentationVisible(bool visible)
    {
        if (storyCanvas != null)
            storyCanvas.enabled = visible;
        if (!visible)
            speechAudio?.StopSpeech();
    }

    private void Update()
    {
        if (input == null)
            return;
        if (available && input.NotebookPressed)
        {
            visible = !visible;
            DormitoryStoryCheckpoint.NotebookVisible = visible;
            notebook.SetActive(visible);
        }
        // Во время звука поедания управление уже заблокировано, но отметку последнего дела ещё видно.
        bool showCompletedMeal = returning && inventory.MealEaten;
        notebook.SetActive(
            available
                && visible
                && (input.IsGameplayInputEnabled || showCompletedMeal)
                && Time.timeScale > 0f
        );
        prompt.text = input.IsGameplayInputEnabled ? tutorialPrompt ?? interaction.Prompt : "";
    }

    private void Refresh()
    {
        for (int i = 0; i < rows.Length; i++)
            rows[i].gameObject.SetActive(showCookingTasks ? i < 4 || anomaly || returning : i == 0);

        if (!showCookingTasks)
        {
            rows[0].text =
                tutorialPrompt == null ? "1. Проверить холодильник" : "1. Задержать дыхание";
            rows[0].fontStyle = FontStyles.Bold;
            return;
        }

        string[] labels =
        {
            "Найти кастрюлю",
            "Добыть сосиску",
            "Приготовить сосиску",
            "Съесть сосиску",
            "Найти выход",
        };
        bool[] done =
        {
            inventory.FoundPot,
            inventory.FoundSausage,
            inventory.MealPrepared,
            inventory.MealEaten,
            returning,
        };
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].text = (i + 1) + ". " + labels[i];
            rows[i].fontStyle =
                FontStyles.Bold | (done[i] ? FontStyles.Strikethrough : FontStyles.Normal);
        }
    }

    public void Say(string text, float duration = 2.5f)
    {
        if (message != null)
            StopCoroutine(message);
        speechAudio?.StopSpeech();
        message = StartCoroutine(Type(text, duration));
    }

    public IEnumerator Type(string text, float duration)
    {
        narrative.text = text;
        narrative.maxVisibleCharacters = 0;
        narrative.ForceMeshUpdate();
        int count = narrative.textInfo.characterCount;
        for (int i = 1; i <= count; i++)
        {
            narrative.maxVisibleCharacters = i;
            if (storyCanvas.enabled)
                speechAudio?.PlayCharacter(narrative.textInfo.characterInfo[i - 1].character);
            yield return new WaitForSeconds(0.035f);
        }
        yield return new WaitForSeconds(duration);
        narrative.text = "";
    }

    public static Canvas CreateCanvas(string name, Transform parent, int order)
    {
        GameObject root = new(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(parent, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static Image Panel(
        string name,
        Transform parent,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        Color color
    )
    {
        GameObject go = new(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public TMP_Text Text(
        string name,
        Transform parent,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        float fontSize,
        string value,
        Color color
    )
    {
        GameObject go = new(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TMP_Text label = go.GetComponent<TMP_Text>();
        label.font = font;
        label.fontSize = fontSize;
        if (notebook != null && parent == notebook.transform)
            label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.text = value;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private static void AddShadow(TMP_Text label)
    {
        Shadow shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Color.black;
        shadow.effectDistance = new Vector2(2, -2);
    }

    private void OnDestroy()
    {
        if (inventory != null)
            inventory.Changed -= Refresh;
    }
}
