using UnityEngine;

/// <summary>Создаёт пар или дым и воспроизводит звуки воды и приготовления.</summary>
public sealed class CookingEffects : MonoBehaviour
{
    private AudioSource source;
    private AudioClip generatedClip;
    private ParticleSystem particles;
    private Material particleMaterial;

    private void EnsureSource()
    {
        if (source != null)
            return;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1.5f;
        source.maxDistance = 12f;
        source.volume = 0.3f;
        source.rolloffMode = AudioRolloffMode.Linear;
    }

    public void PlayWater()
    {
        EnsureSource();
        ReplaceClip(false);
        source.loop = false;
        source.Play();
    }

    public void BeginCooking(Transform point, bool water, Material template, AudioClip boilingLoop)
    {
        EnsureSource();
        if (water && boilingLoop != null)
            source.clip = boilingLoop;
        else
            ReplaceClip(!water);
        source.loop = true;
        source.Play();
        CreateCloud(
            point,
            water,
            template,
            water ? new Color(0.85f, 0.88f, 0.9f, 0.18f) : new Color(0.15f, 0.13f, 0.12f, 0.4f),
            1f
        );
    }

    /// <summary>Создаёт облако без звуков готовки, увеличивая размер частиц.</summary>
    public void BeginSmoke(Transform point, Material template, Color tint, float sizeMultiplier)
    {
        CreateCloud(point, false, template, tint, Mathf.Max(0.1f, sizeMultiplier));
    }

    /// <summary>Прекращает выпуск дыма; оставшиеся частицы плавно исчезают за время жизни.</summary>
    public void FadeSmoke()
    {
        if (particles != null)
            particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void CreateCloud(
        Transform point,
        bool water,
        Material template,
        Color tint,
        float sizeMultiplier
    )
    {
        if (particles != null)
            Destroy(particles.gameObject);
        if (particleMaterial != null)
            Destroy(particleMaterial);

        GameObject cloud = new(water ? "Steam" : "Smoke");
        cloud.transform.SetParent(point != null ? point : transform, false);
        particles = cloud.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(
            0.08f * sizeMultiplier,
            0.18f * sizeMultiplier
        );
        main.startColor = tint;
        main.maxParticles = 50;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = water ? 9f : 15f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.12f;
        cloud.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.5f));
        var color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[]
            {
                new GradientAlphaKey(0, 0),
                new GradientAlphaKey(1, 0.2f),
                new GradientAlphaKey(0, 1),
            }
        );
        color.color = gradient;
        if (template != null)
        {
            particleMaterial = new Material(template);
            particleMaterial.SetFloat("_Surface", 1f);
            particleMaterial.SetFloat("_Blend", 0f);
            particleMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            particleMaterial.SetFloat(
                "_DstBlend",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
            );
            particleMaterial.SetFloat("_ZWrite", 0f);
            particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            particleMaterial.renderQueue = 3000;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
        }
        particles.Play();
    }

    private void ReplaceClip(bool frying)
    {
        source.Stop();
        if (generatedClip != null)
            Destroy(generatedClip);
        const int rate = 22050;
        float[] samples = new float[rate * 2];
        System.Random random = new(frying ? 17 : 29);
        float filtered = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float noise = (float)random.NextDouble() * 2f - 1f;
            filtered = Mathf.Lerp(filtered, noise, frying ? 0.65f : 0.08f);
            float envelope = 0.6f + 0.2f * Mathf.Sin(i * 2f * Mathf.PI * 3f / rate);
            samples[i] = filtered * envelope * (frying ? 0.4f : 0.7f);
        }
        generatedClip = AudioClip.Create(
            frying ? "Sizzle" : "Water",
            samples.Length,
            1,
            rate,
            false
        );
        generatedClip.SetData(samples, 0);
        source.clip = generatedClip;
    }

    /// <summary>Останавливает звук готовки, когда еда готова.</summary>
    public void StopCookingSound()
    {
        if (source != null)
            source.Stop();
    }

    public void StopCooking()
    {
        StopCookingSound();
        if (particles != null)
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDestroy()
    {
        if (particles != null)
            Destroy(particles.gameObject);
        if (generatedClip != null)
            Destroy(generatedClip);
        if (particleMaterial != null)
            Destroy(particleMaterial);
    }
}
