using UnityEngine;

/// <summary>Приостанавливает анимации монстра, когда его тело не перемещается.</summary>
[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
public sealed class MonsterAnimationDriver : MonoBehaviour
{
    [SerializeField, Min(0f)]
    private float movementThreshold = 0.05f;

    private Animator[] animators;
    private float[] playbackSpeeds;
    private AnimatorUpdateMode[] updateModes;
    private Vector3 previousPosition;
    private bool scareActive;

    private void Awake()
    {
        animators = GetComponentsInChildren<Animator>(true);
        playbackSpeeds = new float[animators.Length];
        updateModes = new AnimatorUpdateMode[animators.Length];
        for (int i = 0; i < animators.Length; i++)
        {
            playbackSpeeds[i] = animators[i].speed;
            updateModes[i] = animators[i].updateMode;
        }
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
    }

    private void LateUpdate()
    {
        if (scareActive)
            return;

        Vector3 movement = transform.position - previousPosition;
        previousPosition = transform.position;
        movement.y = 0f;
        bool moving =
            Time.deltaTime > 0f
            && movement.sqrMagnitude > Mathf.Pow(movementThreshold * Time.deltaTime, 2f);
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null)
                animators[i].speed = moving ? playbackSpeeds[i] : 0f;
        }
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
