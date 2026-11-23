using UnityEngine;

/// <summary>Опорная точка комнаты или пролёта в мире.</summary>
[DisallowMultipleComponent]
public sealed class LevelNavigationAnchor : MonoBehaviour
{
    [SerializeField]
    private string areaId;

    /// <summary>Устойчивый идентификатор области в пределах уровня.</summary>
    public string AreaId => areaId;
}
