using UnityEngine;

/// <summary>Управляет звуком включения, трансляцией и поломкой телевизора.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Television))]
public sealed class TelevisionAudio : MonoBehaviour
{
    [SerializeField]
    private AudioSource broadcast;

    [SerializeField]
    private AudioSource breaking;

    [SerializeField]
    private AudioSource effects;

    [SerializeField]
    private AudioClip powerOn;

    [SerializeField]
    private AudioClip breakEnd;

    private Television television;

    private void Awake()
    {
        television = GetComponent<Television>();
    }

    private void OnEnable()
    {
        television.StateChanged += ApplyState;
        if (IsBroadcasting(television.CurrentState))
            broadcast.Play();
        if (television.CurrentState == Television.State.Breaking)
            breaking.Play();
    }

    private void OnDisable()
    {
        television.StateChanged -= ApplyState;
        broadcast.Stop();
        breaking.Stop();
        effects.Stop();
    }

    private void ApplyState(Television.State previous, Television.State current)
    {
        if (IsBroadcasting(previous) != IsBroadcasting(current))
        {
            if (IsBroadcasting(current))
                broadcast.Play();
            else
                broadcast.Stop();
        }

        if (current == Television.State.Breaking)
            breaking.Play();
        else if (previous == Television.State.Breaking)
            breaking.Stop();

        if (previous == Television.State.Off && current == Television.State.Working)
            effects.PlayOneShot(powerOn);
        else if (current == Television.State.Broken)
            effects.PlayOneShot(breakEnd);
    }

    private static bool IsBroadcasting(Television.State state) =>
        state is Television.State.Working or Television.State.Breaking;
}
