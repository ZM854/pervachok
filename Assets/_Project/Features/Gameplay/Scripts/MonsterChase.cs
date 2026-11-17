using System;
using UnityEngine;

/// <summary>Ведёт активную погоню по шуму действий игрока и проверяет поимку.</summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterHearing), typeof(MonsterApproach), typeof(MazeRouteFollower))]
public sealed class MonsterChase : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float chaseSpeed = 4.6f;

    [SerializeField, Min(0f)]
    private float captureDistance = 0.9f;

    private MonsterHearing hearing;
    private MonsterApproach approach;
    private MazeRouteFollower follower;
    private CharacterController monsterController;
    private CharacterController playerController;
    private Vector3? heardActionPosition;
    private bool hasCaughtPlayer;

    /// <summary>Показывает, ведёт ли монстр активную погоню по слышимому действию.</summary>
    public bool IsChasing { get; private set; }

    /// <summary>Срабатывает один раз при поимке игрока.</summary>
    public event Action PlayerCaught;

    private void Awake()
    {
        hearing = GetComponent<MonsterHearing>();
        approach = GetComponent<MonsterApproach>();
        follower = GetComponent<MazeRouteFollower>();
        monsterController = GetComponent<CharacterController>();
        if (hearing.PlayerNoise != null)
            playerController = hearing.PlayerNoise.GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        hearing.NoiseHeard += RememberAction;
    }

    private void OnDisable()
    {
        hearing.NoiseHeard -= RememberAction;
        heardActionPosition = null;
        StopChase();
    }

    private void RememberAction(MazeNoise noise)
    {
        if (
            noise.Kind
            is MazeNoiseKind.Walking
                or MazeNoiseKind.Sprinting
                or MazeNoiseKind.Interaction
        )
            heardActionPosition = noise.Position;
    }

    private void Update()
    {
        // Шум публикуется после движения игрока. Маршрут монстра обновляется следом.
        if (!heardActionPosition.HasValue)
        {
            StopChase();
            return;
        }

        if (!IsChasing)
        {
            IsChasing = true;
            approach.SetMovementSuspended(true);
            follower.SetSpeedOverride(chaseSpeed);
        }

        follower.SetDestination(heardActionPosition.Value);
        heardActionPosition = null;
    }

    private void LateUpdate()
    {
        if (hasCaughtPlayer || !IsChasing || !follower.HasRoute || playerController == null)
            return;

        Vector3 offset = playerController.transform.position - transform.position;
        if (offset.sqrMagnitude > captureDistance * captureDistance || !HasClearPathToPlayer())
            return;

        hasCaughtPlayer = true;
        PlayerCaught?.Invoke();
    }

    private void StopChase()
    {
        if (!IsChasing)
            return;

        IsChasing = false;
        follower.ClearDestination();
        follower.SetSpeedOverride(null);
        approach.SetMovementSuspended(false);
    }

    private bool HasClearPathToPlayer()
    {
        Vector3 origin = monsterController.bounds.center;
        Vector3 offset = playerController.bounds.center - origin;
        float distance = offset.magnitude;
        if (distance == 0f)
            return true;

        // Проверяем препятствия между капсулами и исключаем коллайдеры обоих персонажей.
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            offset / distance,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        foreach (RaycastHit hit in hits)
        {
            Transform obstacle = hit.collider.transform;
            if (!obstacle.IsChildOf(transform) && !obstacle.IsChildOf(playerController.transform))
                return false;
        }

        return true;
    }
}
