using System;
using UnityEngine;

/// <summary>Сообщает о входе игрока в проём выхода.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class LevelExitTrigger : MonoBehaviour
{
    [SerializeField]
    private CharacterController player;

    /// <summary>Срабатывает, когда коллайдер назначенного игрока входит в триггер.</summary>
    public event Action PlayerEntered;

    private void OnTriggerEnter(Collider other)
    {
        if (isActiveAndEnabled && other == player)
            PlayerEntered?.Invoke();
    }
}
