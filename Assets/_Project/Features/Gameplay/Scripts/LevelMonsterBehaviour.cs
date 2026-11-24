using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>Управляет поведением слепого монстра в Level01.</summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent), typeof(NavMeshMonsterHearing))]
public sealed class LevelMonsterBehaviour : MonoBehaviour, IPlayerCatchSource
{
    /// <summary>Текущее поведение монстра.</summary>
    public enum State
    {
        KeepingDistance,
        CheckingBreath,
        Chasing,
        CheckingLastHeardArea,
        Retreating,
        MovingToDistraction,
        BreakingDistraction,
    }

    [SerializeField]
    private Transform player;

    [SerializeField]
    private Camera playerCamera;

    [SerializeField]
    private Transform environment;

    [SerializeField]
    private Vector2 patrolDistance = new(24f, 30f);

    [SerializeField]
    private Vector2 patrolSpeed = new(2.2f, 3.2f);

    [SerializeField]
    private Vector2 directionChangeInterval = new(5f, 8f);

    [SerializeField, Min(0.1f)]
    private float playerAreaInterval = 2f;

    [SerializeField, Min(1)]
    private int patrolLegsBetweenPasses = 3;

    [SerializeField, Min(0f)]
    private float breathCheckSpeed = 3.2f;

    [SerializeField, Min(0f)]
    private float breathCheckWait = 1.25f;

    [SerializeField, Min(0f)]
    private float breathConfirmationDistance = 4.5f;

    [SerializeField, Min(0.01f)]
    private float breathConfirmationTime = 0.65f;

    [SerializeField, Min(0.01f)]
    private float breathSignalGap = 0.45f;

    [SerializeField, Min(0f)]
    private float chaseSpeed = 3.2f;

    [SerializeField, Min(0f)]
    private float signalLossDelay = 0.8f;

    [SerializeField, Min(0f)]
    private float captureDistance = 0.9f;

    [SerializeField, Min(0f)]
    private float lastHeardAreaSpeed = 4.8f;

    [SerializeField, Min(0f)]
    private float retreatSpeed = 8.5f;

    [SerializeField, Min(0f)]
    private float retreatDistance = 48f;

    [SerializeField, Min(0f)]
    private float retreatDuration = 8f;

    [SerializeField, Min(1)]
    private int retreatLegCount = 3;

    [SerializeField]
    private Vector2 suddenMoveInterval = new(18f, 28f);

    [SerializeField, Range(0f, 1f)]
    private float suddenMoveChance = 0.2f;

    [SerializeField, Min(0f)]
    private float suddenMoveMaximumDistance = 48f;

    [SerializeField, Min(0f)]
    private float suddenMovePlayerClearance = 12f;

    [SerializeField, Min(0f)]
    private float distractionSpeed = 6.5f;

    [SerializeField, Min(0f)]
    private float postDistractionGrace = 5f;

    private NavMeshAgent agent;
    private NavMeshMonsterHearing hearing;
    private LevelMonsterNavigation navigation;
    private PlayerBreathHold playerBreathHold;
    private float nextAreaUpdate;
    private float nextPatrolDecision;
    private int patrolLegs;
    private bool passingThroughArea;
    private bool areaChanged;

    private float checkUntil;
    private Vector3 lastBreathPosition;
    private float lastBreathAt;
    private float firstCloseBreathAt;
    private float lastCloseBreathAt;

    private GameplayNoise? heardAction;
    private (GameplayNoise Noise, float Distance)? heardBreath;
    private Vector3 lastSignalPosition;
    private float lastSignalAt;
    private float retreatUntil;
    private float remainingRetreatDistance;
    private int remainingRetreatLegs;
    private bool hasCaughtPlayer;

    private float nextSuddenMoveAt;
    private float suddenMoveBlockedUntil;
    private Transform distractionTarget;
    private Vector3 distractionDestination;
    private float distractionBreakDuration;
    private float breakEndsAt;

    /// <summary>Текущее игровое состояние монстра.</summary>
    public State CurrentState { get; private set; }

#if UNITY_EDITOR
    /// <summary>Последний сигнал, принятый монстром для обработки в Play Mode.</summary>
    public (GameplayNoise Noise, float Distance)? LastHeardNoise { get; private set; }
#endif

    /// <summary>Срабатывает один раз при поимке игрока за попытку.</summary>
    public event Action PlayerCaught;

    /// <summary>Срабатывает при начале новой погони.</summary>
    public event Action ChaseStarted;

    /// <summary>Срабатывает, когда монстр проверил последнюю область и начал отход.</summary>
    public event Action RetreatStarted;

    /// <summary>Срабатывает у опоры телевизора при начале поломки.</summary>
    public event Action<Transform> DistractionArrived;

    /// <summary>Передаёт опору телевизора и результат поломки при завершении отвлечения.</summary>
    public event Action<Transform, bool> DistractionEnded;

    private bool IsDistracted =>
        CurrentState is State.MovingToDistraction or State.BreakingDistraction;

    /// <summary>Измеряет полный маршрут до опоры без смены цели монстра.</summary>
    public bool TryGetDistractionPathLength(Transform approach, out float distance)
    {
        distance = 0f;
        if (!CanAcceptDistraction(approach))
            return false;

        navigation ??= new LevelMonsterNavigation(agent, environment);
        return navigation.TryMeasurePathTo(approach.position, out distance);
    }

    /// <summary>Переключает монстра на достижимый телевизор и принимает длительность его поломки.</summary>
    public bool TryDistract(Transform approach, float breakDuration)
    {
        if (!(breakDuration >= 0f) || float.IsInfinity(breakDuration) || !CanAcceptDistraction(approach))
            return false;

        navigation ??= new LevelMonsterNavigation(agent, environment);
        if (!navigation.TryMoveTo(approach.position, out distractionDestination))
            return false;

        distractionTarget = approach;
        distractionBreakDuration = breakDuration;
        heardAction = null;
        heardBreath = null;
        CurrentState = State.MovingToDistraction;
        agent.speed = distractionSpeed;
        return true;
    }

    private bool CanAcceptDistraction(Transform approach) =>
        isActiveAndEnabled
        && Time.timeScale > 0f
        && environment != null
        && agent != null
        && agent.isOnNavMesh
        && !hasCaughtPlayer
        && !IsDistracted
        && approach != null
        && approach.gameObject.activeInHierarchy;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        hearing = GetComponent<NavMeshMonsterHearing>();
        playerBreathHold = player != null ? player.GetComponent<PlayerBreathHold>() : null;
    }

    private void OnEnable()
    {
        hearing.NoiseHeard += HandleNoise;
        ScheduleSuddenMove();
    }

    private void OnDisable()
    {
        bool cancelledDistraction = IsDistracted;
        Transform approach = distractionTarget;
        hearing.NoiseHeard -= HandleNoise;
        if (agent.isOnNavMesh)
            agent.ResetPath();

        CurrentState = State.KeepingDistance;
        navigation = null;
        nextAreaUpdate = 0f;
        nextPatrolDecision = 0f;
        patrolLegs = 0;
        passingThroughArea = false;
        areaChanged = false;
        heardAction = null;
        heardBreath = null;
#if UNITY_EDITOR
        LastHeardNoise = null;
#endif
        distractionTarget = null;
        suddenMoveBlockedUntil = 0f;
        if (cancelledDistraction)
            DistractionEnded?.Invoke(approach, false);
    }

    private void LateUpdate()
    {
        if (Time.timeScale == 0f || environment == null || hasCaughtPlayer)
            return;

        if (IsDistracted)
        {
            UpdateDistraction();
            return;
        }

        if (!agent.isOnNavMesh)
            return;

        navigation ??= new LevelMonsterNavigation(agent, environment);
        ResolveNoise();

        switch (CurrentState)
        {
            case State.KeepingDistance:
                if (!TrySuddenMove())
                    UpdatePatrol();
                break;
            case State.CheckingBreath:
                UpdateBreathCheck();
                break;
            case State.Chasing:
                UpdateChase();
                break;
            case State.CheckingLastHeardArea:
                UpdateLastHeardAreaCheck();
                break;
            case State.Retreating:
                UpdateRetreat();
                break;
        }
    }

    private void UpdatePatrol()
    {
        float now = Time.time;
        if (player != null && now >= nextAreaUpdate)
        {
            nextAreaUpdate = now + playerAreaInterval;
            if (navigation.RefreshPlayerArea(player.position))
            {
                areaChanged = true;
                passingThroughArea = false;
                nextPatrolDecision = now;
            }
        }

        if (!navigation.PreparePatrol() || now < nextPatrolDecision)
            return;

        bool moving = HasActivePath();
        if (passingThroughArea && moving)
            return;

        nextPatrolDecision =
            now + Random.Range(directionChangeInterval.x, directionChangeInterval.y);
        float distance = navigation.DistanceToPlayerArea();
        bool inRange = distance >= patrolDistance.x && distance <= patrolDistance.y;
        if (moving && !areaChanged && !inRange)
            return;

        // После нескольких обычных маршрутов проходим через примерную область, чтобы проверить её слухом.
        passingThroughArea =
            !passingThroughArea
            && patrolLegs >= patrolLegsBetweenPasses
            && (inRange || !moving)
            && navigation.TryPassThroughPlayerArea();
        if (passingThroughArea)
            patrolLegs = 0;
        else if (navigation.TryChoosePatrolTarget(patrolDistance, distance, inRange))
            patrolLegs++;
        else
            return;

        areaChanged = false;
        agent.speed = Random.Range(patrolSpeed.x, patrolSpeed.y);
    }

    private void HandleNoise(GameplayNoise noise, float acousticDistance)
    {
        if (IsDistracted)
            return;

#if UNITY_EDITOR
        LastHeardNoise = (noise, acousticDistance);
#endif
        if (noise.Kind == MazeNoiseKind.Breathing)
            heardBreath = (noise, acousticDistance);
        else
            heardAction = noise;
    }

    private void ResolveNoise()
    {
        var action = heardAction;
        var breath = heardBreath;
        heardAction = null;
        heardBreath = null;

        // Новое слышимое действие имеет приоритет над задержкой дыхания в этом кадре.
        if (action is GameplayNoise heard && TryChase(heard.Position))
            return;

        if (playerBreathHold != null && playerBreathHold.IsHoldingBreath)
        {
            if (CurrentState == State.Chasing)
                CheckLastHeardArea();
            return;
        }

        if (breath is not { } signal)
            return;

        if (CurrentState == State.Chasing)
            TryChase(signal.Noise.Position);
        else
            ProcessBreath(signal.Noise, signal.Distance);
    }

    private void ProcessBreath(GameplayNoise noise, float acousticDistance)
    {
        if (CurrentState != State.CheckingBreath)
        {
            if (!navigation.TryCheckArea(noise.Position))
                return;

            CurrentState = State.CheckingBreath;
            agent.speed = breathCheckSpeed;
            lastCloseBreathAt = float.NegativeInfinity;
            checkUntil = 0f;
        }

        float now = Time.time;
        lastBreathPosition = noise.Position;
        lastBreathAt = now;
        if (acousticDistance > breathConfirmationDistance)
        {
            lastCloseBreathAt = float.NegativeInfinity;
            return;
        }

        if (now - lastCloseBreathAt > breathSignalGap)
            firstCloseBreathAt = now;
        lastCloseBreathAt = now;

        if (now - firstCloseBreathAt >= breathConfirmationTime)
            TryChase(noise.Position);
    }

    private void UpdateBreathCheck()
    {
        if (HasActivePath())
            return;

        float now = Time.time;
        if (
            now - lastBreathAt <= breathSignalGap
            && (lastBreathPosition - agent.nextPosition).sqrMagnitude > 0.25f
            && navigation.TryMoveToSound(lastBreathPosition)
        )
        {
            checkUntil = 0f;
            return;
        }

        if (checkUntil == 0f)
            checkUntil = now + breathCheckWait;
        if (now < checkUntil)
            return;

        ReturnToPatrol();
    }

    private bool TryChase(Vector3 source)
    {
        if (!navigation.TryMoveToSound(source))
            return false;

        bool started = CurrentState != State.Chasing;
        lastSignalPosition = source;
        lastSignalAt = Time.time;
        CurrentState = State.Chasing;
        agent.speed = chaseSpeed;
        if (started)
            ChaseStarted?.Invoke();
        return true;
    }

    private void UpdateChase()
    {
        if (Time.time - lastSignalAt > signalLossDelay)
        {
            CheckLastHeardArea();
            return;
        }

        if (
            player == null
            || (player.position - agent.nextPosition).sqrMagnitude
                > captureDistance * captureDistance
            || !navigation.CanReachPlayer(player.position)
        )
            return;

        hasCaughtPlayer = true;
        PlayerCaught?.Invoke();
    }

    private void CheckLastHeardArea()
    {
        if (!navigation.TryCheckLastHeardArea(lastSignalPosition))
        {
            ReturnToPatrol();
            return;
        }

        CurrentState = State.CheckingLastHeardArea;
        agent.speed = lastHeardAreaSpeed;
    }

    private void UpdateLastHeardAreaCheck()
    {
        if (HasActivePath())
            return;
        if (!navigation.HasReachedLastHeardArea())
        {
            ReturnToPatrol();
            return;
        }

        CurrentState = State.Retreating;
        agent.speed = retreatSpeed;
        retreatUntil = Time.time + retreatDuration;
        remainingRetreatDistance = retreatDistance;
        remainingRetreatLegs = retreatLegCount;
        UpdateRetreat();
        if (CurrentState == State.Retreating)
            RetreatStarted?.Invoke();
    }

    private void UpdateRetreat()
    {
        if (Time.time >= retreatUntil)
        {
            ReturnToPatrol();
            return;
        }

        if (HasActivePath())
            return;

        if (
            remainingRetreatLegs <= 0
            || !navigation.TryChooseRetreatTarget(remainingRetreatDistance, out float length)
        )
        {
            ReturnToPatrol();
            return;
        }

        remainingRetreatDistance -= length;
        remainingRetreatLegs--;
    }

    private bool TrySuddenMove()
    {
        if (
            Time.time < suddenMoveBlockedUntil
            || Time.time < nextSuddenMoveAt
            || playerCamera == null
            || !playerCamera.isActiveAndEnabled
            || player == null
        )
            return false;

        ScheduleSuddenMove();
        if (suddenMoveChance <= 0f || (suddenMoveChance < 1f && Random.value >= suddenMoveChance))
            return false;

        float clearance = Mathf.Max(suddenMovePlayerClearance, captureDistance + agent.radius);
        if (
            !navigation.TryWarpOffscreen(
                playerCamera,
                player.position,
                player.forward,
                clearance,
                suddenMoveMaximumDistance
            )
        )
            return false;

        ReturnToPatrol();
        return true;
    }

    private void ScheduleSuddenMove()
    {
        nextSuddenMoveAt =
            Time.time + Mathf.Max(0.1f, Random.Range(suddenMoveInterval.x, suddenMoveInterval.y));
    }

    private void UpdateDistraction()
    {
        if (
            distractionTarget == null
            || !distractionTarget.gameObject.activeInHierarchy
            || !agent.isOnNavMesh
        )
        {
            EndDistraction(false);
            return;
        }

        if (CurrentState == State.BreakingDistraction)
        {
            if (Time.time >= breakEndsAt)
                EndDistraction(true);
            return;
        }

        if (HasActivePath())
            return;
        if (
            Vector3.Distance(agent.nextPosition, distractionDestination)
            > agent.stoppingDistance + 0.2f
        )
        {
            EndDistraction(false);
            return;
        }

        agent.ResetPath();
        agent.transform.rotation = Quaternion.Euler(0f, distractionTarget.eulerAngles.y, 0f);
        CurrentState = State.BreakingDistraction;
        breakEndsAt = Time.time + distractionBreakDuration;
        DistractionArrived?.Invoke(distractionTarget);
    }

    private void EndDistraction(bool completed)
    {
        Transform target = distractionTarget;
        distractionTarget = null;
        if (completed)
            suddenMoveBlockedUntil = Time.time + postDistractionGrace;

        ReturnToPatrol();
        DistractionEnded?.Invoke(target, completed);
    }

    private void ReturnToPatrol()
    {
        if (agent.isOnNavMesh)
            agent.ResetPath();
        CurrentState = State.KeepingDistance;
        nextAreaUpdate = Time.time;
        nextPatrolDecision = Time.time;
        passingThroughArea = false;
    }

    private bool HasActivePath() =>
        agent.pathPending
        || (
            agent.hasPath
            && agent.pathStatus == NavMeshPathStatus.PathComplete
            && agent.remainingDistance > agent.stoppingDistance
        );
}
