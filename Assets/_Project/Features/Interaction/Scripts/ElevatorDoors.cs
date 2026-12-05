using UnityEngine;

/// <summary>Открывает две створки лифта; перемещение между этажами пока не реализовано.</summary>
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
    private bool opening;

    /// <summary>Точка перед дверями, доступная игроку из холла.</summary>
    public Transform InteractionPoint => interactionPoint;

    /// <summary>Разрешает новое открытие только у исправно настроенного закрытого лифта.</summary>
    public bool CanOpen => isActiveAndEnabled && !opening && leftDoor != null && rightDoor != null;

    /// <summary>Показывает, что обе створки закончили открываться.</summary>
    public bool IsOpen =>
        opening
        && leftDoor != null
        && rightDoor != null
        && Vector3.Distance(leftDoor.localPosition, leftClosed + Vector3.left * slideDistance)
            < 0.001f
        && Vector3.Distance(rightDoor.localPosition, rightClosed + Vector3.right * slideDistance)
            < 0.001f;

    private void Awake()
    {
        if (leftDoor != null)
            leftClosed = leftDoor.localPosition;
        if (rightDoor != null)
            rightClosed = rightDoor.localPosition;
    }

    /// <summary>Принимает одно открытие. Двери остаются открытыми до перезагрузки сцены.</summary>
    public bool TryOpen()
    {
        if (!CanOpen || Time.timeScale <= 0f)
            return false;

        opening = true;
        return true;
    }

    private void Update()
    {
        if (!opening || leftDoor == null || rightDoor == null)
            return;

        float step = slideSpeed * Time.deltaTime;
        leftDoor.localPosition = Vector3.MoveTowards(
            leftDoor.localPosition,
            leftClosed + Vector3.left * slideDistance,
            step
        );
        rightDoor.localPosition = Vector3.MoveTowards(
            rightDoor.localPosition,
            rightClosed + Vector3.right * slideDistance,
            step
        );
    }
}
