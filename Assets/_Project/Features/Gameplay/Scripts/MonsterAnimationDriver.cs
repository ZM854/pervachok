using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Управляет движением, упреждающим наклоном в проходах и анимацией скримера.</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
public sealed class MonsterAnimationDriver : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float movementThreshold = 0.05f;

    [SerializeField]
    private Transform environment;

    [SerializeField, Min(0f)]
    private float roomTransitionLeadDistance = 3f;

    [SerializeField, Min(0.1f)]
    private float doorwayExitDistance = 1.25f;

    [SerializeField, Min(0.1f)]
    private float doorwayHalfWidth = 1.75f;

    [SerializeField, Min(0f)]
    private float crouchBlendDuration = 0.03f;

    private static readonly int BetweenRooms = Animator.StringToHash("BetweenRooms");
    private static readonly int CrouchState = Animator.StringToHash(
        "Base Layer.MonsterBetweenRooms"
    );
    private NavMeshAgent agent;
    private Transform[] doorways;
    private Dictionary<Transform, MonsterRoomArea> doorwayRooms;
    private Transform activeDoorway;
    private float approachSide;
    private bool wasBending;
    private Animator[] animators;
    private float[] playbackSpeeds;
    private AnimatorUpdateMode[] updateModes;
    private Vector3 previousPosition;
    private bool scareActive;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        agent = GetComponent<NavMeshAgent>();
        doorways = CollectDoorways();
        if (doorways.Length == 0)
            Debug.LogWarning(
                "В Environment не найдены точки Port комнат для наклона монстра.",
                this
            );

        float[] previousSpeeds = playbackSpeeds;
        animators = GetComponentsInChildren<Animator>(true);
        playbackSpeeds = new float[animators.Length];
        updateModes = new AnimatorUpdateMode[animators.Length];
        for (int i = 0; i < animators.Length; i++)
        {
            // Перекомпиляция во время паузы не должна запоминать временный speed = 0 как обычную скорость.
            playbackSpeeds[i] =
                animators[i].speed > 0f ? animators[i].speed
                : previousSpeeds != null && i < previousSpeeds.Length && previousSpeeds[i] > 0f
                    ? previousSpeeds[i]
                : 1f;
            updateModes[i] = animators[i].updateMode;
        }
    }

    private Transform[] CollectDoorways()
    {
        doorwayRooms = new Dictionary<Transform, MonsterRoomArea>();
        if (environment == null)
            return System.Array.Empty<Transform>();

        HashSet<Transform> found = new();
        foreach (MonsterRoomArea room in environment.GetComponentsInChildren<MonsterRoomArea>(true))
        {
            // Берём Port только у комнат: модули коридоров тоже имеют Port на каждом стыке.
            for (
                Transform root = room.transform;
                root != null && root != environment;
                root = root.parent
            )
            {
                bool hasPorts = false;
                for (int i = 0; i < root.childCount; i++)
                {
                    Transform child = root.GetChild(i);
                    if (!child.name.StartsWith("Port ", System.StringComparison.Ordinal))
                        continue;
                    found.Add(child);
                    doorwayRooms[child] = room;
                    hasPorts = true;
                }
                if (hasPorts)
                    break;
            }
        }
        Transform[] result = new Transform[found.Count];
        found.CopyTo(result);
        return result;
    }

    private void OnEnable()
    {
        if (animators == null || doorways == null || doorwayRooms == null)
            Initialize();
        previousPosition = transform.position;
        activeDoorway = null;
        wasBending = false;
    }

    private void LateUpdate()
    {
        if (scareActive || Time.timeScale <= 0f)
            return;

        Vector3 movement = transform.position - previousPosition;
        previousPosition = transform.position;
        movement.y = 0f;
        bool moving =
            Time.deltaTime > 0f
            && movement.sqrMagnitude > Mathf.Pow(movementThreshold * Time.deltaTime, 2f);
        if (Time.deltaTime > 0f)
            UpdateDoorway(movement, moving);

        // При остановке в проёме сохраняем наклон, а не переключаемся в прямую стойку.
        bool bending = activeDoorway != null;
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;
            if (animator.runtimeAnimatorController != null)
            {
                animator.SetBool(BetweenRooms, bending);
                if (bending && !wasBending && animator.HasState(0, CrouchState))
                {
                    // Наклонённая поза есть уже в начале 001. Запускаем её в этом кадре,
                    // не ожидая следующего обновления и очереди переходов контроллера.
                    animator.speed = playbackSpeeds[i];
                    animator.CrossFadeInFixedTime(CrouchState, crouchBlendDuration, 0, 0f);
                    animator.Update(0f);
                }
            }
            bool completingBend =
                bending
                && animator.runtimeAnimatorController != null
                && animator.HasState(0, CrouchState)
                && (
                    animator.IsInTransition(0)
                    || animator.GetCurrentAnimatorStateInfo(0).fullPathHash != CrouchState
                );
            animator.speed = moving || completingBend ? playbackSpeeds[i] : 0f;
        }
        wasBending = bending;
    }

    private void UpdateDoorway(Vector3 movement, bool moving)
    {
        // Warp не является подходом к двери; старый путь после него может быть неактуален.
        if (movement.sqrMagnitude > 9f)
        {
            activeDoorway = null;
            return;
        }

        if (activeDoorway != null)
        {
            Vector3 normal = FlatDirection(activeDoorway.forward);
            Vector3 offset = transform.position - activeDoorway.position;
            float signedDistance = Vector3.Dot(offset, normal) * approachSide;
            float lateral = Mathf.Abs(Vector3.Dot(offset, FlatDirection(activeDoorway.right)));
            bool turningAway =
                moving
                && signedDistance > 0.3f
                && Vector3.Dot(movement.normalized, normal) * approachSide > 0.5f;
            if (
                !activeDoorway.gameObject.activeInHierarchy
                || signedDistance < -doorwayExitDistance
                || signedDistance > roomTransitionLeadDistance + 0.5f
                || lateral > doorwayHalfWidth + 1f
                || turningAway
                || IsDoorwayWithoutCrouching(activeDoorway, movement)
            )
                activeDoorway = null;
        }

        if (activeDoorway == null && moving && TryFindDoorwayAhead(movement, out Transform doorway))
        {
            activeDoorway = doorway;
            float side = Vector3.Dot(
                transform.position - doorway.position,
                FlatDirection(doorway.forward)
            );
            approachSide =
                Mathf.Abs(side) > 0.01f
                    ? Mathf.Sign(side)
                    : -Mathf.Sign(Vector3.Dot(movement, FlatDirection(doorway.forward)));
        }
    }

    private bool TryFindDoorwayAhead(Vector3 movement, out Transform doorway)
    {
        doorway = null;
        if (roomTransitionLeadDistance <= 0f)
            return false;

        Vector3 start = transform.position;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh && agent.hasPath)
        {
            // Существующий маршрут пригоден и во время пересчёта нового пути.
            Vector3[] corners = agent.path.corners;
            float remaining = roomTransitionLeadDistance;
            for (int i = corners.Length > 1 ? 1 : 0; i < corners.Length && remaining > 0f; i++)
            {
                Vector3 end = Vector3.MoveTowards(start, corners[i], remaining);
                float length = Vector3.Distance(start, end);
                if (length <= 0.001f)
                    continue;
                if (TryCrossDoorway(start, end, out doorway))
                    return true;
                remaining -= length;
                start = end;
            }
            if (corners.Length > 0)
                return false;
        }

        // ИИ может сбросить путь в том же кадре. Проверяем фактическое направление,
        // чтобы не терять упреждение из-за hasPath/pathPending перед самым проходом.
        Vector3 projected = start + movement.normalized * roomTransitionLeadDistance;
        if (!TryCrossDoorway(start, projected, out doorway))
            return false;
        Vector3 origin = start + Vector3.up * 0.5f;
        Vector3 target = doorway.position + Vector3.up * 0.5f;
        foreach (
            RaycastHit hit in Physics.RaycastAll(
                origin,
                (target - origin).normalized,
                Vector3.Distance(origin, target),
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            )
        )
        {
            if (hit.transform.IsChildOf(environment))
            {
                doorway = null;
                return false;
            }
        }
        return true;
    }

    private bool TryCrossDoorway(Vector3 start, Vector3 end, out Transform doorway)
    {
        doorway = null;
        float closest = float.PositiveInfinity;
        Vector3 segment = end - start;
        foreach (Transform port in doorways)
        {
            if (port == null || !port.gameObject.activeInHierarchy)
                continue;
            if (IsDoorwayWithoutCrouching(port, segment))
                continue;
            Vector3 normal = FlatDirection(port.forward);
            float denominator = Vector3.Dot(segment, normal);
            if (Mathf.Abs(denominator) < 0.00001f)
                continue;
            float fraction = -Vector3.Dot(start - port.position, normal) / denominator;
            if (fraction < 0f || fraction > 1f || fraction >= closest)
                continue;
            Vector3 crossing = start + segment * fraction;
            Vector3 offset = crossing - port.position;
            if (
                Mathf.Abs(Vector3.Dot(offset, FlatDirection(port.right))) > doorwayHalfWidth
                || Mathf.Abs(offset.y) > 1f
            )
                continue;
            closest = fraction;
            doorway = port;
        }
        return doorway != null;
    }

    private bool IsDoorwayWithoutCrouching(Transform doorway, Vector3 movement)
    {
        if (!doorwayRooms.TryGetValue(doorway, out MonsterRoomArea room) || room == null)
            return false;

        if (!room.CrouchOnEntry && !room.CrouchOnExit)
            return true;

        Vector3 normal = FlatDirection(doorway.forward);
        float interiorSide = Vector3.Dot(room.Center - doorway.position, normal);
        float direction = Vector3.Dot(movement, normal) * interiorSide;
        return direction < -0.00001f
            ? !room.CrouchOnExit
            : direction > 0.00001f && !room.CrouchOnEntry;
    }

    private static Vector3 FlatDirection(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }

    /// <summary>Воспроизводит назначенное состояние скримера в замороженном мире.</summary>
    public void BeginScare(string statePath)
    {
        scareActive = true;
        int state = string.IsNullOrWhiteSpace(statePath) ? 0 : Animator.StringToHash(statePath);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;
            if (
                state != 0
                && animator.runtimeAnimatorController != null
                && animator.HasState(0, state)
            )
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.speed = playbackSpeeds[i];
                animator.Play(state, 0, 0f);
            }
            else
                animator.speed = 0f;
        }
    }

    /// <summary>Замораживает последний кадр позы скримера.</summary>
    public void HoldScarePose()
    {
        foreach (Animator animator in animators)
        {
            if (animator != null)
                animator.speed = 0f;
        }
    }

    /// <summary>Возвращает обычный режим проигрывания.</summary>
    public void EndScare()
    {
        scareActive = false;
        if (animators == null)
            return;
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null)
            {
                animators[i].speed = playbackSpeeds[i];
                animators[i].updateMode = updateModes[i];
            }
        }
    }

    private void OnDisable() => EndScare();
}
