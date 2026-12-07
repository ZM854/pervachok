using UnityEngine;

/// <summary>При загрузке меняет яркость ламп только своей сцены, сохраняя общие префабы.</summary>
[DisallowMultipleComponent]
public sealed class LevelLightIntensity : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)]
    private float intensityMultiplier = 0.4f;

    private void Awake()
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (Light source in root.GetComponentsInChildren<Light>(true))
                source.intensity *= intensityMultiplier;
        }
    }
}
