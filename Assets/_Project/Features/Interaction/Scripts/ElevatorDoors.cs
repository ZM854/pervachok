using UnityEngine;

/// <summary>Открывает и закрывает две створки лифта.</summary>
[DisallowMultipleComponent]
public sealed class ElevatorDoors : MonoBehaviour
{
    [SerializeField]
    private Transform leftDoor;

    [SerializeField]
    private Transform rightDoor;

    [SerializeField]
    private Transform interactionPoint;

    [SerializeField, Min(0.1f)]
    private float slideDistance = 1.15f;

    [SerializeField, Min(0.1f)]
    private float slideSpeed = 1.2f;

    private Vector3 leftClosed;
    private Vector3 rightClosed;
    private bool targetOpen;

    /// <summary>Точка перед дверями, доступная игроку из холла.</summary>
    public Transform InteractionPoint => interactionPoint;

    /// <summary>Разрешает новое открытие только у исправно настроенного закрытого лифта.</summary>
    public bool CanOpen => isActiveAndEnabled && IsClosed;

    /// <summary>Показывает, что обе створки закончили открываться.</summary>
    public bool IsOpen =>
        targetOpen
        && AreAt(
            leftClosed + Vector3.left * slideDistance,
            rightClosed + Vector3.right * slideDistance
        );

    /// <summary>Показывает, что обе створки закончили закрываться.</summary>
    public bool IsClosed => !targetOpen && AreAt(leftClosed, rightClosed);

    private void Awake()
    {
        if (leftDoor != null)
            leftClosed = leftDoor.localPosition;
        if (rightDoor != null)
            rightClosed = rightDoor.localPosition;
    }

    /// <summary>Начинает открывать закрытые створки.</summary>
    public bool TryOpen()
    {
        if (!CanOpen || Time.timeScale <= 0f)
            return false;

        targetOpen = true;
        return true;
    }

    /// <summary>Начинает закрывать открытые створки.</summary>
    public bool TryClose()
    {
        if (!isActiveAndEnabled || !IsOpen || Time.timeScale <= 0f)
            return false;

        targetOpen = false;
        return true;
    }

    private void Update()
    {
        if (leftDoor == null || rightDoor == null)
            return;

        float step = slideSpeed * Time.deltaTime;
        leftDoor.localPosition = Vector3.MoveTowards(
            leftDoor.localPosition,
            targetOpen ? leftClosed + Vector3.left * slideDistance : leftClosed,
            step
        );
        rightDoor.localPosition = Vector3.MoveTowards(
            rightDoor.localPosition,
            targetOpen ? rightClosed + Vector3.right * slideDistance : rightClosed,
            step
        );
    }

    private bool AreAt(Vector3 left, Vector3 right) =>
        leftDoor != null
        && rightDoor != null
        && (leftDoor.localPosition - left).sqrMagnitude < 0.000001f
        && (rightDoor.localPosition - right).sqrMagnitude < 0.000001f;
}
