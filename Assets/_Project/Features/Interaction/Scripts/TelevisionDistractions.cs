using System.Collections.Generic;
using UnityEngine;

/// <summary>Хранит очередь включённых телевизоров и связывает их состояния с действиями монстра.</summary>
[DisallowMultipleComponent]
public sealed class TelevisionDistractions : MonoBehaviour
{
    private sealed class Request
    {
        public readonly Television Television;
        public readonly Transform Approach;
        public float RetryAt;

        public Request(Television television)
        {
            Television = television;
            Approach = television.MonsterApproach;
        }
    }

    [SerializeField]
    private LevelMonsterBehaviour monster;

    [SerializeField]
    private bool allowWithoutMonster;

    [SerializeField, Min(0f)]
    private float breakDuration = 20f;

    [SerializeField, Min(0.1f)]
    private float retryDelay = 1f;

    // Активный запрос остаётся на своём месте, чтобы при отмене сохранить порядок активаций.
    private readonly List<Request> requests = new();
    private Request active;

    /// <summary>Проверяет доступность телевизора, включая отдельный режим спокойного этажа.</summary>
    public bool CanActivate(Television television) =>
        isActiveAndEnabled
        && Time.timeScale > 0f
        && (monster != null || allowWithoutMonster)
        && television != null
        && television.isActiveAndEnabled
        && television.CurrentState == Television.State.Off
        && (monster == null || television.MonsterApproach != null);

    /// <summary>Включает телевизор и передаёт отвлечение монстру, когда он может его принять.</summary>
    public bool TryActivate(Television television)
    {
        if (!CanActivate(television))
            return false;

        television.SetState(Television.State.Working);
        // На спокойном этаже телевизор работает без очереди отвлечения и поломки.
        if (monster != null)
        {
            requests.Add(new Request(television));
            TryDispatch();
        }
        return true;
    }

    private void OnEnable()
    {
        if (monster == null)
            return;

        monster.DistractionArrived += HandleArrival;
        monster.DistractionEnded += HandleEnd;
    }

    private void OnDisable()
    {
        if (monster == null)
            return;

        monster.DistractionArrived -= HandleArrival;
        monster.DistractionEnded -= HandleEnd;
    }

    private void Update()
    {
        TryDispatch();
    }

    private void TryDispatch()
    {
        if (
            active != null
            || requests.Count == 0
            || Time.timeScale == 0f
            || monster == null
            || !monster.isActiveAndEnabled
        )
            return;

        requests.RemoveAll(request => request.Television == null);
        float now = Time.time;
        Request nearest = null;
        float shortestDistance = float.PositiveInfinity;

        foreach (Request request in requests)
        {
            if (!request.Television.isActiveAndEnabled || now < request.RetryAt)
                continue;

            if (!monster.TryGetDistractionPathLength(request.Approach, out float distance))
            {
                request.RetryAt = now + retryDelay;
                continue;
            }

            // При равной длине остаётся первый в порядке активации.
            if (distance >= shortestDistance)
                continue;

            nearest = request;
            shortestDistance = distance;
        }

        if (nearest == null)
            return;

        if (monster.TryDistract(nearest.Approach, breakDuration))
            active = nearest;
        else
            nearest.RetryAt = now + retryDelay;
    }

    private void HandleArrival(Transform approach)
    {
        if (active != null && active.Approach == approach && active.Television != null)
            active.Television.SetState(Television.State.Breaking);
    }

    private void HandleEnd(Transform approach, bool completed)
    {
        if (active == null || active.Approach != approach)
            return;

        Request ended = active;
        active = null;
        if (completed)
            requests.Remove(ended);
        else
            ended.RetryAt = Time.time + retryDelay;

        if (ended.Television != null)
            ended.Television.SetState(completed ? Television.State.Broken : Television.State.Working);

        TryDispatch();
    }
}
