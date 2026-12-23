using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class ParkourLevel
{
    private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
    private static readonly int AtmosphereThicknessId = Shader.PropertyToID("_AtmosphereThickness");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

    private Material originalSkybox;

    private void SetupLighting(ParkourLevelTheme theme)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = theme.FogColor;
        RenderSettings.fogDensity = theme.FogDensity;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = theme.AmbientSky;
        RenderSettings.ambientEquatorColor = theme.AmbientEquator;
        RenderSettings.ambientGroundColor = theme.AmbientGround;
        RenderSettings.reflectionIntensity = 0.72f;

        var sunLight = RenderSettings.sun;
        if (sunLight == null)
        {
            var lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    sunLight = l;
                    break;
                }
            }
        }
        if (sunLight == null)
            sunLight = Node("Matahari", transform, Vector3.zero).gameObject.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.color = theme.SunColor;
        sunLight.intensity = theme.SunIntensity;
        sunLight.shadows = LightShadows.Soft;
        sunLight.shadowStrength = 0.80f;
        sunLight.transform.rotation = Quaternion.Euler(theme.SunEuler);
        RenderSettings.sun = sunLight;

        if (RenderSettings.skybox != null)
        {
            originalSkybox = RenderSettings.skybox;
            runtimeSkybox = new Material(originalSkybox);
            runtimeSkybox.SetColor(SkyTintId, theme.SkyTint);
            runtimeSkybox.SetColor(GroundColorId, theme.GroundColor);
            runtimeSkybox.SetFloat(AtmosphereThicknessId, 0.96f);
            runtimeSkybox.SetFloat(ExposureId, 1.05f);
            RenderSettings.skybox = runtimeSkybox;
        }
    }

    private static void StartClouds(ParticleSystem clouds)
    {
        if (clouds == null) return;
        clouds.Simulate(36f, false, true, false);
        clouds.Play();
    }

    private ParticleSystem BuildCoinSparkles()
    {
        var sparkles = Particles("Kilauan Koin", transform, Vector3.zero, sparkMaterial);
        var main = sparkles.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.33f, 0.78f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.29f);
        main.gravityModifier = 0.33f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = sparkles.emission;
        emission.enabled = false;
        var shape = sparkles.shape;
        shape.enabled = false;
        FadeParticles(sparkles, 0.03f, 0.48f);
        return sparkles;
    }

    private static ParticleSystem Particles(string name, Transform parent, Vector3 position, Material material)
    {
        var particle = Node(name, parent, position).gameObject.AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particle.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particle;
    }

    private static void FadeParticles(ParticleSystem particle, float fadeInEnd, float fadeOutStart)
    {
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd),
                new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f)
            });
        var overLife = particle.colorOverLifetime;
        overLife.enabled = true;
        overLife.color = fade;
    }
}
