using System;
using UnityEngine;

/// <summary>Управляет маршрутом монстра при приближении, погоне и потере цели.</summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterHearing), typeof(MazeRouteFollower))]
public sealed class MonsterBehaviour : MonoBehaviour, IPlayerCatchSource
{
    private enum PursuitPhase
    {
        Approach,
        Chasing,
        ReturningToLastPosition,
        RunningPastLastPosition,
        CheckingLastHeardArea,
    }

    [SerializeField, Min(0f)]
    private float approachRadius = 3f;

    [SerializeField, Min(0f)]
    private float chaseSpeed = 3.2f;

    [SerializeField, Min(0f)]
    private float captureDistance = 0.9f;

    [SerializeField, Min(0f)]
    private float runPastDuration = 1.5f;

    private MonsterHearing hearing;
    private MazeRouteFollower follower;
    private CharacterController monsterController;
    private CharacterController playerController;
    private PlayerBreathHold playerBreathHold;
    private MazeNoise? heardAction;
    private MazeArea lastActionArea;
    private MazeArea approachAnchorArea;
    private MazeArea approachPlannedFrom;
    private MazeArea approachPlannedFor;
    private MazeArea previousPatrolArea;
    private PursuitPhase phase;
    private float runPastTimeRemaining;
    private bool playerCollisionIgnored;
    private bool hasCaughtPlayer;

    /// <summary>Показывает, ведёт ли монстр активную погоню по слышимому действию.</summary>
    public bool IsChasing => phase == PursuitPhase.Chasing;

    /// <summary>Срабатывает один раз при поимке игрока.</summary>
    public event Action PlayerCaught;

    private void Awake()
    {
        hearing = GetComponent<MonsterHearing>();
        follower = GetComponent<MazeRouteFollower>();
        monsterController = GetComponent<CharacterController>();
        if (hearing.PlayerNoise != null)
        {
            playerController = hearing.PlayerNoise.GetComponent<CharacterController>();
            playerBreathHold = hearing.PlayerNoise.GetComponent<PlayerBreathHold>();
        }
    }

    private void OnEnable()
    {
        hearing.NoiseHeard += RememberNoise;
    }

    private void OnDisable()
    {
        hearing.NoiseHeard -= RememberNoise;
        heardAction = null;
        approachAnchorArea = null;
        ReturnToApproach();
    }

    private void RememberNoise(MazeNoise noise)
    {
        if (noise.Kind == MazeNoiseKind.Breathing)
            approachAnchorArea = noise.Area;
        else if (
            noise.Kind
            is MazeNoiseKind.Walking
                or MazeNoiseKind.Sprinting
                or MazeNoiseKind.Interaction
        )
            heardAction = noise;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        // Шум публикуется после движения игрока. Маршрут монстра обновляется следом.
        if (heardAction is MazeNoise noise)
        {
            heardAction = null;
            lastActionArea = noise.Area;
            if (!IsChasing)
                follower.SetSpeedOverride(chaseSpeed);

            RestorePlayerCollision();
            phase = PursuitPhase.Chasing;
            follower.SetDestination(noise.Position, noise.Area);
            return;
        }

        if (
            phase is (PursuitPhase.Chasing or PursuitPhase.ReturningToLastPosition)
            && playerBreathHold != null
            && playerBreathHold.IsHoldingBreath
        )
        {
            // При задержке дыхания остаётся ориентир на комнату, где прозвучало последнее действие.
            phase = PursuitPhase.CheckingLastHeardArea;
            approachAnchorArea = lastActionArea;
            IgnorePlayerCollision();
            follower.ClearDestination();
            follower.SetSpeedOverride(null);
            follower.SetDestination(lastActionArea.Waypoint, lastActionArea);
            return;
        }

        if (IsChasing)
        {
            phase = PursuitPhase.ReturningToLastPosition;
            IgnorePlayerCollision();
        }
        else if (phase == PursuitPhase.Approach)
        {
            UpdateApproach();
        }
    }

    private void UpdateApproach()
    {
        MazeLayout layout = hearing.Layout;
        MazeArea current = hearing.CurrentArea;
        if (layout == null || current == null || approachAnchorArea == null)
            return;

        MazeRouteStatus status = follower.Status;
        if (
            approachAnchorArea == approachPlannedFor
            && status != MazeRouteStatus.Arrived
            && (status != MazeRouteStatus.Idle || current == approachPlannedFrom)
        )
            return;

        approachPlannedFrom = current;
        approachPlannedFor = approachAnchorArea;
        MazeArea next = MonsterApproach.ChooseArea(
            layout,
            current,
            approachAnchorArea,
            approachRadius,
            ref previousPatrolArea
        );
        if (next == null)
            follower.ClearDestination();
        else
            follower.SetDestination(next.Waypoint, next);
    }

    private void LateUpdate()
    {
        if (Time.timeScale == 0f)
            return;

        switch (phase)
        {
            case PursuitPhase.Chasing:
                TryCatchPlayer();
                break;
            case PursuitPhase.ReturningToLastPosition:
                CheckLastPositionArrival();
                break;
            case PursuitPhase.CheckingLastHeardArea:
                if (follower.Status != MazeRouteStatus.Moving)
                    ReturnToApproach();
                break;
            case PursuitPhase.RunningPastLastPosition:
                runPastTimeRemaining -= Time.deltaTime;
                if (runPastTimeRemaining <= 0f)
                    ReturnToApproach();
                else if (follower.Status == MazeRouteStatus.Arrived)
                    follower.ContinueForward();
                else if (follower.Status == MazeRouteStatus.Blocked)
                    follower.ClearDestination();
                break;
        }
    }

    private void CheckLastPositionArrival()
    {
        MazeRouteStatus status = follower.Status;
        if (status is MazeRouteStatus.Blocked or MazeRouteStatus.Idle)
        {
            ReturnToApproach();
            return;
        }

        if (status != MazeRouteStatus.Arrived)
            return;

        if (runPastDuration <= 0f)
        {
            ReturnToApproach();
            return;
        }

        phase = PursuitPhase.RunningPastLastPosition;
        runPastTimeRemaining = runPastDuration;
        follower.ContinueForward();
    }

    private void TryCatchPlayer()
    {
        if (
            hasCaughtPlayer
            || follower.Status is not (MazeRouteStatus.Moving or MazeRouteStatus.Arrived)
            || playerController == null
        )
            return;

        Vector3 offset = playerController.transform.position - transform.position;
        if (offset.sqrMagnitude > captureDistance * captureDistance || !HasClearPathToPlayer())
            return;

        hasCaughtPlayer = true;
        PlayerCaught?.Invoke();
    }

    private void ReturnToApproach()
    {
        phase = PursuitPhase.Approach;
        runPastTimeRemaining = 0f;
        lastActionArea = null;
        approachPlannedFrom = null;
        approachPlannedFor = null;
        previousPatrolArea = null;
        RestorePlayerCollision();
        follower.ClearDestination();
        follower.SetSpeedOverride(null);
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
