using System;
using UnityEngine;

/// <summary>Ведёт погоню по шуму действий игрока, обрабатывает потерю цели и проверяет поимку.</summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterHearing), typeof(MonsterApproach), typeof(MazeRouteFollower))]
public sealed class MonsterChase : MonoBehaviour
{
    private const float StalledRouteTimeout = 0.5f;
    private const float MovementTolerance = 0.0001f;

    private enum PursuitPhase
    {
        Approach,
        Chasing,
        ReturningToLastPosition,
        RunningPastLastPosition,
    }

    [SerializeField, Min(0f)]
    private float chaseSpeed = 4.6f;

    [SerializeField, Min(0f)]
    private float captureDistance = 0.9f;

    [SerializeField, Min(0f)]
    private float runPastDuration = 1.5f;

    private MonsterHearing hearing;
    private MonsterApproach approach;
    private MazeRouteFollower follower;
    private CharacterController monsterController;
    private CharacterController playerController;
    private Vector3? heardActionPosition;
    private Vector3 positionBeforeMovement;
    private PursuitPhase phase;
    private float runPastTimeRemaining;
    private float stalledRouteTime;
    private bool playerCollisionIgnored;
    private bool hasCaughtPlayer;

    /// <summary>Показывает, ведёт ли монстр активную погоню по слышимому действию.</summary>
    public bool IsChasing => phase == PursuitPhase.Chasing;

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
        ReturnToApproach();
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
        if (heardActionPosition is Vector3 position)
        {
            heardActionPosition = null;
            if (phase == PursuitPhase.Approach)
            {
                approach.SetMovementSuspended(true);
                follower.SetSpeedOverride(chaseSpeed);
            }

            RestorePlayerCollision();
            phase = PursuitPhase.Chasing;
            follower.SetDestination(position);
            return;
        }

        if (IsChasing)
        {
            phase = PursuitPhase.ReturningToLastPosition;
            stalledRouteTime = 0f;
            IgnorePlayerCollision();
        }

        if (phase == PursuitPhase.ReturningToLastPosition)
            positionBeforeMovement = transform.position;
    }

    private void LateUpdate()
    {
        switch (phase)
        {
            case PursuitPhase.Chasing:
                TryCatchPlayer();
                break;
            case PursuitPhase.ReturningToLastPosition:
                CheckLastPositionArrival();
                break;
            case PursuitPhase.RunningPastLastPosition:
                runPastTimeRemaining -= Time.deltaTime;
                if (runPastTimeRemaining <= 0f)
                    ReturnToApproach();
                else if (follower.HasArrived)
                    follower.ContinueForward();
                break;
        }
    }

    private void CheckLastPositionArrival()
    {
        if (!follower.HasRoute)
        {
            ReturnToApproach();
            return;
        }

        if (follower.HasArrived)
        {
            if (runPastDuration <= 0f)
            {
                ReturnToApproach();
                return;
            }

            phase = PursuitPhase.RunningPastLastPosition;
            runPastTimeRemaining = runPastDuration;
            follower.ContinueForward();
            return;
        }

        // Даже при связном графе путь может перекрыть физическое препятствие.
        stalledRouteTime =
            (transform.position - positionBeforeMovement).sqrMagnitude
            > MovementTolerance * MovementTolerance
                ? 0f
                : stalledRouteTime + Time.deltaTime;
        if (stalledRouteTime >= StalledRouteTimeout)
            ReturnToApproach();
    }

    private void TryCatchPlayer()
    {
        if (hasCaughtPlayer || !follower.HasRoute || playerController == null)
            return;

        Vector3 offset = playerController.transform.position - transform.position;
        if (offset.sqrMagnitude > captureDistance * captureDistance || !HasClearPathToPlayer())
            return;

        hasCaughtPlayer = true;
        PlayerCaught?.Invoke();
    }

    private void ReturnToApproach()
    {
        if (phase == PursuitPhase.Approach)
            return;

        phase = PursuitPhase.Approach;
        RestorePlayerCollision();
        follower.ClearDestination();
        follower.SetSpeedOverride(null);
        approach.SetMovementSuspended(false);
    }

    private void IgnorePlayerCollision()
    {
        if (
            playerController == null
            || Physics.GetIgnoreCollision(monsterController, playerController)
        )
            return;

        Physics.IgnoreCollision(monsterController, playerController);
        playerCollisionIgnored = true;
    }

    private void RestorePlayerCollision()
    {
        if (!playerCollisionIgnored)
            return;

        if (playerController != null)
            Physics.IgnoreCollision(monsterController, playerController, false);

        playerCollisionIgnored = false;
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
