using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Затемняет кадр во время сюжетного перехода.</summary>
public sealed class StoryScreenFade : MonoBehaviour
{
    private Image cover;

    public float Opacity
    {
        get => cover.color.a;
        set => cover.color = new Color(0f, 0f, 0f, value);
    }

    public static StoryScreenFade Create(Transform owner, float opacity)
    {
        Canvas canvas = ObjectiveNotebook.CreateCanvas("Story Screen Fade", owner, 1000);
        StoryScreenFade fade = canvas.gameObject.AddComponent<StoryScreenFade>();
        fade.cover = ObjectiveNotebook.Panel(
            "Cover",
            canvas.transform,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            Color.black
        );
        RectTransform rect = fade.cover.rectTransform;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        fade.Opacity = opacity;
        return fade;
    }

    public IEnumerator FadeTo(float target, float duration)
    {
        float start = Opacity;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            Opacity = Mathf.SmoothStep(start, target, elapsed / duration);
            yield return null;
        }
        Opacity = target;
    }

    /// <summary>Удерживает чёрный кадр при загрузке меню и затем раскрывает его.</summary>
    public void RevealAfterLoad(AsyncOperation loading, float duration)
    {
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Reveal(loading, duration));
    }

    private IEnumerator Reveal(AsyncOperation loading, float duration)
    {
        yield return loading;
        yield return null;
        yield return FadeTo(0f, duration);
        Destroy(gameObject);
    }
}
