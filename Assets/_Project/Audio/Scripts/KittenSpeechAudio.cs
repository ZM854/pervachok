using UnityEngine;

/// <summary>Озвучивает появление букв короткими синтетическими писками случайной длительности.</summary>
[DisallowMultipleComponent]
public sealed class KittenSpeechAudio : MonoBehaviour
{
    [SerializeField, Range(0.1f, 3f)]
    [Tooltip("Высота голоса: 1 — обычная, больше — выше, меньше — ниже.")]
    private float pitch = 1.4f;

    [SerializeField, Range(0f, 1f)]
    private float volume = 0.18f;

    [SerializeField]
    [Tooltip("Минимальная и максимальная длительность писка в секундах при Pitch = 1.")]
    private Vector2 beepDuration = new(0.025f, 0.065f);

    private const int SampleRate = 22050;
    private const int VariantCount = 16;
    private AudioSource source;
    private AudioClip[] clips;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = false;
        source.dopplerLevel = 0f;

        clips = new AudioClip[VariantCount];
        for (int i = 0; i < clips.Length; i++)
        {
            float duration = Mathf.Lerp(beepDuration.x, beepDuration.y, i / (VariantCount - 1f));
            int count = Mathf.Max(1, Mathf.CeilToInt(duration * SampleRate));
            float[] samples = new float[count];
            for (int j = 0; j < count; j++)
            {
                float time = j / (float)SampleRate;
                float phase = time * 650f * 2f * Mathf.PI;
                // Нечётные гармоники дают ретро-тембр, а короткая огибающая убирает щелчки.
                float tone = Mathf.Sin(phase) + 0.3f * Mathf.Sin(3f * phase);
                float envelope =
                    Mathf.Clamp01(time / 0.003f) * Mathf.Clamp01((duration - time) / 0.008f);
                samples[j] = tone * envelope * 0.65f;
            }
            clips[i] = AudioClip.Create("Kitten speech " + i, count, 1, SampleRate, false);
            clips[i].SetData(samples, 0);
        }
    }

    /// <summary>Пищит на буквах и цифрах; пробелы, пунктуация и занятый канал оставляют паузу.</summary>
    public void PlayCharacter(char character)
    {
        if (
            !isActiveAndEnabled
            || !char.IsLetterOrDigit(character)
            || Time.timeScale <= 0f
            || AudioListener.pause
            || source == null
            || source.isPlaying
        )
            return;

        source.pitch = pitch;
        source.volume = volume;
        source.clip = clips[Random.Range(0, clips.Length)];
        source.Play();
    }

    /// <summary>Обрывает голос при смене реплики или скрытии сюжетного интерфейса.</summary>
    public void StopSpeech()
    {
        if (source != null)
            source.Stop();
    }

    private void OnValidate()
    {
        beepDuration.x = Mathf.Clamp(beepDuration.x, 0.01f, 0.2f);
        beepDuration.y = Mathf.Clamp(beepDuration.y, beepDuration.x, 0.3f);
    }

    private void OnDisable() => StopSpeech();

    private void OnDestroy()
    {
        if (source != null)
            Destroy(source);
        if (clips == null)
            return;
        foreach (AudioClip clip in clips)
        {
            if (clip != null)
                Destroy(clip);
        }
    }
}
