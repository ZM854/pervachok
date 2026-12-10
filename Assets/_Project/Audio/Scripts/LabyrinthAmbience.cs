using UnityEngine;

/// <summary>Периодически воспроизводит сквозняки аномального этажа.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class LabyrinthAmbience : MonoBehaviour
{
    [SerializeField]
    private AudioClip[] gusts;

    [SerializeField]
    private Vector2 delayRange = new(16f, 32f);

    [SerializeField]
    private LevelMonsterBehaviour monster;

    private AudioSource source;
    private float volume;
    private float nextGustAt;
    private int lastGust;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        volume = source.volume;
    }

    private void OnEnable()
    {
        lastGust = -1;
        source.volume = volume;
        nextGustAt = Time.time + RandomDelay();
    }

    private void Update()
    {
        if (AudioListener.pause || gusts == null || gusts.Length == 0)
            return;

        bool chasing =
            monster != null
            && monster.isActiveAndEnabled
            && monster.CurrentState == LevelMonsterBehaviour.State.Chasing;
        float targetVolume = chasing ? 0f : volume;
        source.volume = Mathf.MoveTowards(
            source.volume,
            targetVolume,
            Time.deltaTime * volume * 4f
        );
        if (chasing)
        {
            nextGustAt = Mathf.Max(nextGustAt, Time.time + 4f);
            return;
        }

        if (Time.time < nextGustAt || source.isPlaying)
            return;

        bool avoidRepeat = lastGust >= 0 && gusts.Length > 1;
        int index = Random.Range(0, avoidRepeat ? gusts.Length - 1 : gusts.Length);
        if (avoidRepeat && index >= lastGust)
            index++;
        lastGust = index;
        source.clip = gusts[index];
        if (source.clip != null)
            source.Play();
        nextGustAt = Time.time + (source.clip != null ? source.clip.length : 0f) + RandomDelay();
    }

    private float RandomDelay()
    {
        float minimum = Mathf.Max(0.1f, delayRange.x);
        return Random.Range(minimum, Mathf.Max(minimum, delayRange.y));
    }

    private void OnDisable() => source.Stop();
}
