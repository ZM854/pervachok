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
    private Vector3 previousPosition;

    private void Awake()
    {
        animators = GetComponentsInChildren<Animator>(true);
        playbackSpeeds = new float[animators.Length];
        for (int i = 0; i < animators.Length; i++)
            playbackSpeeds[i] = animators[i].speed;
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
    }

    private void LateUpdate()
    {
        Vector3 movement = transform.position - previousPosition;
        previousPosition = transform.position;
        movement.y = 0f;
        bool moving = Time.deltaTime > 0f
            && movement.sqrMagnitude > Mathf.Pow(movementThreshold * Time.deltaTime, 2f);
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null)
                animators[i].speed = moving ? playbackSpeeds[i] : 0f;
        }
    }

    private void OnDisable()
    {
        if (animators == null)
            return;

        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null)
                animators[i].speed = playbackSpeeds[i];
        }
    }
}
