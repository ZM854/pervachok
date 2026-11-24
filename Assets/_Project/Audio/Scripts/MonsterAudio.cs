using UnityEngine;
using UnityEngine.AI;

/// <summary>Озвучивает шаги монстра, начало погони и уход после проверки области.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LevelMonsterBehaviour), typeof(NavMeshAgent))]
public sealed class MonsterAudio : MonoBehaviour
{
    [SerializeField]
    private AudioSource footsteps;

    [SerializeField]
    private AudioClip runStep;

    [SerializeField]
    private AudioSource cues;

    [SerializeField]
    private AudioClip chaseCue;

    [SerializeField]
    private AudioClip retreatCue;

    [SerializeField, Range(0f, 1f)]
    private float retreatVolume = 0.65f;

    [SerializeField, Min(0.1f)]
    private float stepDistance = 1.65f;

    private LevelMonsterBehaviour monster;
    private NavMeshAgent agent;
    private float distanceSinceStep;

    private void Awake()
    {
        monster = GetComponent<LevelMonsterBehaviour>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void OnEnable()
    {
        monster.ChaseStarted += PlayChaseCue;
        monster.RetreatStarted += PlayRetreatCue;
    }

    private void Update()
    {
        if (
            !monster.isActiveAndEnabled
            || !agent.isOnNavMesh
            || monster.CurrentState == LevelMonsterBehaviour.State.BreakingDistraction
        )
        {
            distanceSinceStep = 0f;
            return;
        }

        if (AudioListener.pause)
            return;

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        distanceSinceStep += velocity.magnitude * Time.deltaTime;
        if (distanceSinceStep < stepDistance)
            return;

        distanceSinceStep %= stepDistance;
        bool walking = monster.CurrentState is
            LevelMonsterBehaviour.State.KeepingDistance or LevelMonsterBehaviour.State.CheckingBreath;
        footsteps.PlayOneShot(walking ? footsteps.clip : runStep);
    }

    private void OnDisable()
    {
        monster.ChaseStarted -= PlayChaseCue;
        monster.RetreatStarted -= PlayRetreatCue;
        distanceSinceStep = 0f;
        footsteps.Stop();
        cues.Stop();
    }

    private void PlayChaseCue() => PlayCue(chaseCue, 1f);

    private void PlayRetreatCue() => PlayCue(retreatCue, retreatVolume);

    private void PlayCue(AudioClip clip, float volume)
    {
        cues.Stop();
        cues.PlayOneShot(clip, volume);
    }
}
