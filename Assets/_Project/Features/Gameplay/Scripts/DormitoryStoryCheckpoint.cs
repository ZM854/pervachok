using UnityEngine;

/// <summary>Одно контрольное состояние перехода; сохраняется при рестарте лабиринта до новой игры.</summary>
public static class DormitoryStoryCheckpoint
{
    public static bool Active { get; set; }
    public static bool Returning { get; set; }
    public static (
        Vector3 Position,
        Quaternion Rotation,
        float CameraYaw,
        float CameraPitch
    )? ElevatorPose { get; set; }
    public static bool WithWater { get; set; }
    public static bool NotebookVisible { get; set; } = true;
    public static Vector3 LocalPosition { get; set; }
    public static Quaternion LocalRotation { get; set; }
    public static float LocalCameraYaw { get; set; }
    public static float Pitch { get; set; }
    public static float Stamina { get; set; }
    public static bool RequiresSprintPress { get; set; }
    public static float Breath { get; set; }
    public static float BreathCooldown { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        Active = WithWater = Returning = false;
        ElevatorPose = null;
        NotebookVisible = true;
    }
}
