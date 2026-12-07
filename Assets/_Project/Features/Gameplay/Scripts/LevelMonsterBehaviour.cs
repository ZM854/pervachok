using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;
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
        RunningPast,
        WaitingNearLastPosition,
        RunningToNearbyRoom,
    }

    [SerializeField]
    private Transform player;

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
    private float signalLossDelay = 0.8f;

    [SerializeField, Min(0f)]
    private float captureDistance = 0.9f;

    [SerializeField, Min(0f)]
    private float lastHeardAreaSpeed = 4.8f;

    [SerializeField, Min(0f)]
    private float retreatSpeed = 8.5f;

    [SerializeField, Min(0f)]
    private float chaseSpeed = 11f;

    [SerializeField, Min(0f)]
    private float shortRetreatDistance = 36f;

    [SerializeField, Min(0f)]
    private float shortRetreatDuration = 6f;

    [SerializeField, Min(0f)]
    private float longRetreatDistance = 60f;

    [SerializeField, Min(0f)]
    private float longRetreatDuration = 9f;

    [SerializeField, Range(0f, 1f)]
    private float longRetreatChance = 0.2f;

    [SerializeField, Min(1)]
    private int retreatLegCount = 8;

    [SerializeField, Min(0f)]
    private float distractionSpeed = 6.5f;

    [SerializeField, Min(0f)]
    private float postDistractionGrace = 5f;

    [SerializeField, Min(0f)]
    private float runPastSpeed = 11f;

    [SerializeField, Min(0.1f)]
    private float runPastDistance = 6f;

    [SerializeField, Range(0f, 1f)]
    private float runPastChance = 0.5f;

    [SerializeField, Min(0f)]
    private float hiddenPlayerWait = 2f;

    [SerializeField, Min(0.1f)]
    private float runPastTimeout = 5f;

    [SerializeField, Min(0.1f)]
    private float nearbyRoomReturnDelay = 6f;

    [SerializeField, Min(0f)]
    [FormerlySerializedAs("teleportMinimumDistance")]
    private float nearbyRoomMinimumDistance = 8f;

    [SerializeField, Min(0.1f)]
    [FormerlySerializedAs("teleportRadius")]
    private float nearbyRoomRadius = 30f;

    [SerializeField, Min(1f)]
    private float inspectionDistance = 2.5f;

    [SerializeField, Min(0f)]
    private float postRetreatQuietGrace = 2.5f;

    [SerializeField, Min(0.1f)]
    private float nearbyRoomRunSpeed = 8.5f;

    private Vector3 inspectionDestination;
    private Vector3 lastRetreatPosition;
    private float nextRetreatSafetyCheck;
    private Vector3 nearbyRoomDestination;
    private float nearbyRoomRunUntil;
    private float ignoreQuietNoiseUntil;
    private float nearbyRoomReturnAt = float.PositiveInfinity;

    private float waitNearUntil;
    private float runPastUntil;
    private float unseenSeconds;
    private float nextRoomRunTry;

    private bool PlayerIsHidden => playerBreathHold != null && playerBreathHold.IsHoldingBreath;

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
        if (
            !(breakDuration >= 0f)
            || float.IsInfinity(breakDuration)
            || !CanAcceptDistraction(approach)
        )
            return false;

        navigation ??= new LevelMonsterNavigation(agent, environment);
        if (!navigation.TryMoveTo(approach.position, out distractionDestination))
            return false;

        distractionTarget = approach;
        nearbyRoomReturnAt = float.PositiveInfinity;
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
        unseenSeconds = 0f;
        nextRoomRunTry = 0f;
        nearbyRoomReturnAt = float.PositiveInfinity;
        hearing.NoiseHeard += HandleNoise;
    }

    private void OnDisable()
    {
        unseenSeconds = 0f;
        nextRoomRunTry = 0f;
        waitNearUntil = 0f;
        runPastUntil = 0f;
        ignoreQuietNoiseUntil = 0f;
        nearbyRoomReturnAt = float.PositiveInfinity;
        nearbyRoomRunUntil = 0f;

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
            unseenSeconds = 0f;
            UpdateDistraction();
            return;
        }

        if (!agent.isOnNavMesh)
            return;

        navigation ??= new LevelMonsterNavigation(agent, environment);
        ResolveNoise();

        UpdateUnseenTimer();

        switch (CurrentState)
        {
            case State.KeepingDistance:
                if (!TryStartNearbyRoomRun())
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
            case State.RunningPast:
                UpdateRunningPast();
                break;
            case State.RunningToNearbyRoom:
                UpdateNearbyRoomRun();
                break;
            case State.WaitingNearLastPosition:
                UpdateWaitingNearLastPosition();
                break;
        }
    }

    private void UpdatePatrol()
    {
        // После отхода не назначаем маршрут обратно к игроку раньше восстановления дыхания.
        // Громкий сигнал по-прежнему может прервать этот период через ResolveNoise.
        if (Time.time < ignoreQuietNoiseUntil)
        {
            if (agent.hasPath)
                agent.ResetPath();
            return;
        }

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
        if (IsDistracted || CurrentState == State.Retreating)
            return;

        // После отхода можно тихо уйти, но спринт и взаимодействия снова выдают игрока.
        if (
            Time.time < ignoreQuietNoiseUntil
            && noise.Kind is MazeNoiseKind.Walking or MazeNoiseKind.Breathing
        )
            return;

        unseenSeconds = 0f;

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
        if (CurrentState == State.Retreating)
        {
            heardAction = null;
            heardBreath = null;
            return;
        }

        // Не переносим тихий сигнал из предыдущего кадра через начало защитного периода.
        if (Time.time < ignoreQuietNoiseUntil)
        {
            heardBreath = null;
            if (heardAction is GameplayNoise quiet && quiet.Kind == MazeNoiseKind.Walking)
                heardAction = null;
        }

        var action = heardAction;
        var breath = heardBreath;
        heardAction = null;
        heardBreath = null;

        // Тихие сигналы не отменяют уже выбранный исход встречи и последующий отход.
        if (
            CurrentState is State.CheckingLastHeardArea or State.WaitingNearLastPosition or State.RunningPast
        )
        {
            breath = null;
            if (action is GameplayNoise quietAction && quietAction.Kind == MazeNoiseKind.Walking)
                action = null;
        }

        // Новое слышимое действие имеет приоритет над задержкой дыхания в этом кадре.
        if (action is GameplayNoise heard && TryChase(heard.Position))
            return;

        if (PlayerIsHidden)
        {
            if (CurrentState == State.Chasing)
                HandleHiddenPlayer();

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

            nearbyRoomReturnAt = float.PositiveInfinity;
            CurrentState = State.CheckingBreath;
            agent.speed = breathCheckSpeed;
            lastCloseBreathAt = float.NegativeInfinity;
            checkUntil = 0f;
        }

        float now = Time.time;
        lastSignalPosition = noise.Position;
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

        BeginRetreat();
    }

    private bool TryChase(Vector3 source)
    {
        if (!navigation.TryMoveToSound(source))
            return false;

        bool started = CurrentState != State.Chasing;
        ignoreQuietNoiseUntil = 0f;
        nearbyRoomReturnAt = float.PositiveInfinity;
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
        if (PlayerIsHidden)
        {
            HandleHiddenPlayer();
            return;
        }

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
        {
            return;
        }

        hasCaughtPlayer = true;
        PlayerCaught?.Invoke();
    }

    private void CheckLastHeardArea()
    {
        float distance = Mathf.Max(inspectionDistance, captureDistance + agent.radius + 0.5f);
        if (
            !navigation.TryApproachAtDistance(
                lastSignalPosition,
                distance,
                out inspectionDestination
            )
        )
        {
            BeginRetreat();
            return;
        }

        CurrentState = State.CheckingLastHeardArea;
        agent.speed = retreatSpeed;
    }

    private void UpdateLastHeardAreaCheck()
    {
        if (HasActivePath())
            return;

        float arrivalDistance = agent.stoppingDistance + 0.3f;

        if (Vector3.Distance(agent.nextPosition, inspectionDestination) > arrivalDistance)
        {
            BeginRetreat();
            return;
        }

        agent.ResetPath();

        Vector3 facing = lastSignalPosition - transform.position;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(facing);

        CurrentState = State.WaitingNearLastPosition;
        waitNearUntil = Time.time + hiddenPlayerWait;
    }

    private void UpdateRetreat()
    {
        // Считаем пройденное расстояние, а не длины только назначенных маршрутов.
        remainingRetreatDistance -= Vector3.Distance(lastRetreatPosition, agent.nextPosition);
        lastRetreatPosition = agent.nextPosition;
        if (Time.time >= retreatUntil || remainingRetreatDistance <= 0f)
        {
            FinishRetreat();
            return;
        }

        Vector3 avoidPosition = player != null ? player.position : lastSignalPosition;
        if (Time.time >= nextRetreatSafetyCheck)
        {
            nextRetreatSafetyCheck = Time.time + 0.25f;
            if (!navigation.IsRetreatPathMovingAway(avoidPosition))
                agent.ResetPath();
        }

        if (HasActivePath())
            return;
        if (
            remainingRetreatLegs <= 0
            || !navigation.TryChooseRetreatTarget(remainingRetreatDistance, avoidPosition, out _)
        )
        {
            FinishRetreat();
            return;
        }
        remainingRetreatLegs--;
    }

    private void FinishRetreat()
    {
        // Два независимых срока: тихий уход и возвращение монстра отсчитываются одновременно.
        ignoreQuietNoiseUntil = Time.time + postRetreatQuietGrace;
        nearbyRoomReturnAt = Time.time + nearbyRoomReturnDelay;
        heardAction = null;
        heardBreath = null;
        lastCloseBreathAt = float.NegativeInfinity;
        firstCloseBreathAt = 0f;
        unseenSeconds = 0f;
        patrolLegs = 0;
        ReturnToPatrol();
    }

    private bool TryStartNearbyRoomRun()
    {
        if (
            (Time.time < nearbyRoomReturnAt && unseenSeconds < nearbyRoomReturnDelay)
            || Time.time < nextRoomRunTry
            || Time.time < suddenMoveBlockedUntil
            || Time.time < ignoreQuietNoiseUntil
            || player == null
        )
            return false;

        nextRoomRunTry = Time.time + 1f;
        if (
            !navigation.TryRunToNearbyRoom(
                player.position,
                nearbyRoomMinimumDistance,
                nearbyRoomRadius,
                out nearbyRoomDestination,
                out float routeLength
            )
        )
            return false;

        unseenSeconds = 0f;
        nearbyRoomReturnAt = float.PositiveInfinity;
        CurrentState = State.RunningToNearbyRoom;
        agent.speed = nearbyRoomRunSpeed;
        nearbyRoomRunUntil = Time.time + routeLength / Mathf.Max(0.1f, nearbyRoomRunSpeed) + 5f;
        return true;
    }

    private void UpdateNearbyRoomRun()
    {
        if (HasActivePath() && Time.time < nearbyRoomRunUntil)
            return;

        // Новая цель выбрана один раз: не следим за перемещением игрока сквозь стены.
        ReturnToPatrol();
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

    private void HandleHiddenPlayer()
    {
        bool runPast = Random.value < runPastChance;

        if (runPast && navigation.TryRunPast(lastSignalPosition, runPastDistance))
        {
            CurrentState = State.RunningPast;
            agent.speed = runPastSpeed;
            runPastUntil = Time.time + runPastTimeout;
            return;
        }

        CheckLastHeardArea();
    }

    private void UpdateWaitingNearLastPosition()
    {
        if (Time.time >= waitNearUntil)
            BeginRetreat();
    }

    private void UpdateRunningPast()
    {
        if (HasActivePath() && Time.time < runPastUntil)
            return;

        BeginRetreat();
    }

    private void BeginRetreat()
    {
        nearbyRoomReturnAt = float.PositiveInfinity;
        if (!navigation.PrepareRetreatFrom(lastSignalPosition))
        {
            FinishRetreat();
            return;
        }

        agent.ResetPath();

        CurrentState = State.Retreating;
        agent.speed = retreatSpeed;

        heardAction = null;
        heardBreath = null;
        unseenSeconds = 0f;
        lastRetreatPosition = agent.nextPosition;
        nextRetreatSafetyCheck = 0f;
        // Обычно даём короткую передышку, изредка — более длинную.
        bool longRetreat = Random.value < longRetreatChance;
        retreatUntil = Time.time + (longRetreat ? longRetreatDuration : shortRetreatDuration);
        remainingRetreatDistance = longRetreat ? longRetreatDistance : shortRetreatDistance;
        remainingRetreatLegs = retreatLegCount;

        UpdateRetreat();

        if (CurrentState == State.Retreating)
            RetreatStarted?.Invoke();
    }

    private void UpdateUnseenTimer()
    {
        if (
            player == null
            || CurrentState != State.KeepingDistance
            || Time.time < suddenMoveBlockedUntil
        )
        {
            unseenSeconds = 0f;
            return;
        }

        bool playerVisible = navigation.CanObservePlayer(
            player.position,
            transform.forward,
            30f,
            120f
        );

        unseenSeconds = playerVisible ? 0f : unseenSeconds + Time.deltaTime;
    }
}
