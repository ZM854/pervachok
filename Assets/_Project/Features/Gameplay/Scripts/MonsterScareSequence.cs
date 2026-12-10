using UnityEngine;
using UnityEngine.AI;

/// <summary>Ставит крупный план монстра после подтверждённой поимки.</summary>
[DisallowMultipleComponent]
public sealed class MonsterScareSequence : MonoBehaviour
{
    [SerializeField]
    private ThirdPersonCamera playerCamera;

    [SerializeField]
    private Transform playerEyes;

    [SerializeField]
    private Transform playerVisual;

    [SerializeField]
    private NavMeshAgent monsterAgent;

    [SerializeField]
    private Transform monsterVisual;

    [SerializeField]
    private Transform monsterFace;

    [SerializeField]
    private MonsterAnimationDriver monsterAnimation;

    [SerializeField]
    private AudioSource scream;

    [SerializeField, Tooltip("Полный путь состояния Animator, например Base Layer.Grab.")]
    private string animationState;

    [SerializeField, Min(0.01f)]
    private float turnDuration = 0.1f;

    [SerializeField, Min(0.01f)]
    private float closeUpDuration = 1f;

    [SerializeField, Range(35f, 90f)]
    private float fieldOfView = 65f;

    [SerializeField, Min(0f)]
    private float shakeDegrees = 5.8f;

    private Renderer[] playerRenderers;
    private bool[] previousPlayerVisibility;
    private Quaternion previousMonsterRotation;
    private bool agentWasStopped;
    private bool agentSuspended;
    private bool presenting;
    private bool screamPending;
    private float screamAt;
    private float finishAt;

    public bool IsPlaying => presenting && isActiveAndEnabled && Time.unscaledTime < finishAt;

    private void Awake()
    {
        if (scream != null)
            scream.ignoreListenerPause = true;
    }

    private void Update()
    {
        if (!screamPending || Time.unscaledTime < screamAt)
            return;

        screamPending = false;
        if (IsPlaying && scream != null)
            scream.Play();
    }

    /// <summary>Фиксирует позы в момент поимки и передаёт ракурс игровой камере.</summary>
    public bool TryBegin()
    {
        if (
            !isActiveAndEnabled
            || presenting
            || playerCamera == null
            || !playerCamera.isActiveAndEnabled
            || playerEyes == null
            || playerVisual == null
            || monsterVisual == null
            || monsterFace == null
            || !monsterFace.gameObject.activeInHierarchy
        )
            return false;

        presenting = true;
        // Синхронизируем крик с крупным планом, пока игровое время и звук мира заморожены.
        screamAt = Time.unscaledTime + turnDuration;
        finishAt = screamAt + closeUpDuration;
        screamPending = scream != null && scream.clip != null;
        previousMonsterRotation = monsterVisual.localRotation;
        FacePlayer();
        if (monsterAgent != null && monsterAgent.isActiveAndEnabled && monsterAgent.isOnNavMesh)
        {
            agentSuspended = true;
            agentWasStopped = monsterAgent.isStopped;
            monsterAgent.isStopped = true;
        }

        playerRenderers = playerVisual.GetComponentsInChildren<Renderer>(true);
        previousPlayerVisibility = new bool[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            previousPlayerVisibility[i] = playerRenderers[i].forceRenderingOff;
            playerRenderers[i].forceRenderingOff = true;
        }

        if (monsterAnimation != null)
            monsterAnimation.BeginScare(animationState);
        playerCamera.BeginCaptureShot(
            playerEyes,
            monsterFace,
            turnDuration,
            closeUpDuration,
            fieldOfView,
            shakeDegrees
        );
        return true;
    }

    /// <summary>Оставляет последний кадр скримера под экраном поражения.</summary>
    public void HoldFinalFrame()
    {
        if (!presenting)
            return;
        StopScream();
        if (monsterAnimation != null)
            monsterAnimation.HoldScarePose();
        if (playerCamera != null)
            playerCamera.HoldCaptureShot();
    }

    private void FacePlayer()
    {
        Transform monster = monsterAgent != null ? monsterAgent.transform : monsterVisual;
        Vector3 direction = Vector3.ProjectOnPlane(
            playerEyes.position - monster.position,
            Vector3.up
        );
        if (direction.sqrMagnitude < 0.0001f)
            return;

        float turn = Vector3.SignedAngle(monster.forward, direction, Vector3.up);
        monsterVisual.rotation = Quaternion.AngleAxis(turn, Vector3.up) * monsterVisual.rotation;
    }

    /// <summary>Снимает постановочный режим при выгрузке или отключении уровня.</summary>
    public void Clear()
    {
        if (!presenting)
            return;
        presenting = false;
        StopScream();
        if (playerCamera != null)
            playerCamera.ClearCaptureShot();
        if (monsterAnimation != null)
            monsterAnimation.EndScare();
        if (monsterVisual != null)
            monsterVisual.localRotation = previousMonsterRotation;
        if (
            agentSuspended
            && monsterAgent != null
            && monsterAgent.isActiveAndEnabled
            && monsterAgent.isOnNavMesh
        )
            monsterAgent.isStopped = agentWasStopped;
        agentSuspended = false;

        for (int i = 0; i < playerRenderers.Length; i++)
        {
            if (playerRenderers[i] != null)
                playerRenderers[i].forceRenderingOff = previousPlayerVisibility[i];
        }
    }

    private void StopScream()
    {
        screamPending = false;
        if (scream != null)
            scream.Stop();
    }

    private void OnDisable() => Clear();
}
