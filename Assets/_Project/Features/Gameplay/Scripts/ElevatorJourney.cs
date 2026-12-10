using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Принимает команду с панели кабины и переводит игрока на жилой этаж.</summary>
public sealed class ElevatorJourney : MonoBehaviour, IInteractable
{
    private const float BlackoutDuration = 0.38f;

    [SerializeField]
    private ElevatorDoors doors;

    [SerializeField]
    private Transform button;

    [SerializeField]
    private BoxCollider cabin;

    [SerializeField]
    private LevelAttempt attempt;

    [SerializeField]
    private PlayerInputReader player;

    [SerializeField]
    private ThirdPersonCamera playerCamera;

    [SerializeField]
    private LevelMonsterBehaviour monster;

    [SerializeField]
    private AudioSource motor;

    [SerializeField]
    private string destination = "Assets/_Project/Levels/Dormitory01.unity";

    private CharacterController body;
    private bool riding;
    private bool monsterWasEnabled;

    public Transform InteractionPoint => button;

    private void Awake() => body = player.GetComponent<CharacterController>();

    public bool CanInteract(PlayerInteraction selector) =>
        isActiveAndEnabled
        && selector.gameObject == player.gameObject
        && !riding
        && attempt.State == LevelAttempt.AttemptState.Playing
        && doors.IsOpen
        && PlayerIsInside();

    public string GetPrompt(PlayerInteraction selector) => "E — Нажать кнопку лифта";

    public void Interact(PlayerInteraction selector)
    {
        if (CanInteract(selector))
            attempt.TryQueueStoryTransition(BeginRide);
    }

    private bool PlayerIsInside()
    {
        // Проецируем капсулу на оси кабины, чтобы она целиком миновала створки.
        Bounds playerBounds = body.bounds;
        Transform cabinTransform = cabin.transform;
        Vector3 center = cabinTransform.InverseTransformPoint(playerBounds.center) - cabin.center;
        Vector3 x = cabinTransform.InverseTransformVector(Vector3.right * playerBounds.extents.x);
        Vector3 z = cabinTransform.InverseTransformVector(Vector3.forward * playerBounds.extents.z);
        Vector3 half = cabin.size * 0.5f;
        return Mathf.Abs(center.x) + Mathf.Abs(x.x) + Mathf.Abs(z.x) <= half.x
            && Mathf.Abs(center.z) + Mathf.Abs(x.z) + Mathf.Abs(z.z) <= half.z
            && Mathf.Abs(center.y) <= half.y;
    }

    private void BeginRide()
    {
        if (!PlayerIsInside() || !doors.TryClose())
            return;

        riding = true;
        attempt.SetScriptedTransition(true);
        player.SetGameplayInputEnabled(false);
        monsterWasEnabled = monster.enabled;
        monster.enabled = false;
        StartCoroutine(Ride());
    }

    private IEnumerator Ride()
    {
        yield return new WaitUntil(() => doors.IsClosed);

        StoryScreenFade fade = StoryScreenFade.Create(transform, 0f);
        float duration = motor.clip != null ? motor.clip.length : 2.4f;
        if (motor.clip != null)
            motor.Play();
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float envelope = Mathf.Sin(Mathf.PI * time / duration);
            playerCamera.VerticalOffset = Mathf.Sin(time * 48f) * envelope * 0.018f;
            fade.Opacity = Mathf.SmoothStep(0f, 1f, 1f - (duration - time) / BlackoutDuration);
            yield return null;
        }
        playerCamera.VerticalOffset = 0f;
        fade.Opacity = 1f;
        yield return null;

        Transform cabinFrame = doors.transform;
        DormitoryStoryCheckpoint.ElevatorPose = (
            cabinFrame.InverseTransformPoint(player.transform.position),
            Quaternion.Inverse(cabinFrame.rotation) * player.transform.rotation,
            Mathf.DeltaAngle(cabinFrame.eulerAngles.y, playerCamera.Yaw),
            playerCamera.Pitch
        );
        DormitoryStoryCheckpoint.Returning = true;
        if (TryLoadDestination())
            yield break;

        DormitoryStoryCheckpoint.Returning = false;
        DormitoryStoryCheckpoint.ElevatorPose = null;
        yield return fade.FadeTo(0f, BlackoutDuration);
        Destroy(fade.gameObject);
        doors.TryOpen();
        yield return new WaitUntil(() => doors.IsOpen);
        monster.enabled = monsterWasEnabled;
        player.SetGameplayInputEnabled(true);
        attempt.SetScriptedTransition(false);
        riding = false;
    }

    private bool TryLoadDestination()
    {
        try
        {
            if (SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single) != null)
                return true;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(exception.Message, this);
        }

        Debug.LogError($"Не удалось загрузить этаж лифта: {destination}.", this);
        return false;
    }

    private void OnDisable()
    {
        if (!riding)
            return;
        if (playerCamera != null)
            playerCamera.VerticalOffset = 0f;
        if (attempt != null)
            attempt.SetScriptedTransition(false);
        if (player != null)
            player.SetGameplayInputEnabled(true);
    }
}
