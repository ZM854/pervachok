using System;
using UnityEngine;

/// <summary>Хранит состояние телевизора и показывает его на экране.</summary>
[DisallowMultipleComponent]
public sealed class Television : MonoBehaviour
{
    /// <summary>Состояния телевизора в течение попытки.</summary>
    public enum State
    {
        Off,
        Working,
        Breaking,
        Broken,
    }

    [SerializeField]
    private Transform interactionPoint;

    [SerializeField]
    private Transform monsterApproach;

    [SerializeField]
    private GameObject offScreen;

    [SerializeField]
    private GameObject workingScreen;

    [SerializeField]
    private GameObject breakingScreen;

    [SerializeField]
    private GameObject brokenScreen;

    /// <summary>Точка на передней панели для проверки доступа игрока.</summary>
    public Transform InteractionPoint => interactionPoint;

    /// <summary>Сценовая опора, к которой монстр подходит для поломки.</summary>
    public Transform MonsterApproach => monsterApproach;

    /// <summary>Текущее состояние экземпляра в этой попытке.</summary>
    public State CurrentState { get; private set; } = State.Off;

    /// <summary>Передаёт предыдущее и новое состояния телевизора.</summary>
    public event Action<State, State> StateChanged;

    private void Awake()
    {
        SetState(State.Off);
    }

    /// <summary>Применяет состояние, полученное от системы взаимодействия.</summary>
    public void SetState(State state)
    {
        State previous = CurrentState;
        CurrentState = state;
        offScreen.SetActive(state == State.Off);
        workingScreen.SetActive(state == State.Working);
        breakingScreen.SetActive(state == State.Breaking);
        brokenScreen.SetActive(state == State.Broken);
        if (previous != state)
            StateChanged?.Invoke(previous, state);
    }
}
