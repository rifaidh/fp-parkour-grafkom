using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class ParkourLevel
{
    [SerializeField] private Texture2D coinBaseMap = null;
    [SerializeField] private Texture2D coinNormalMap = null;

    private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
    private static readonly int AtmosphereThicknessId = Shader.PropertyToID("_AtmosphereThickness");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int WindowLitColorId = Shader.PropertyToID("_WindowLitColor");
    private static readonly int WindowCoolColorId = Shader.PropertyToID("_WindowCoolColor");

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
            var sky = Own(new Material(originalSkybox));
            sky.SetColor(SkyTintId, theme.SkyTint);
            sky.SetColor(GroundColorId, theme.GroundColor);
            sky.SetFloat(AtmosphereThicknessId, 0.96f);
            sky.SetFloat(ExposureId, 1.05f);
            RenderSettings.skybox = sky;
        }

    }

    private ParticleSystem BuildClouds()
    {
        var clouds = Particles("Lautan Awan", transform, new Vector3(0, FallHeight, 30f),
            ParticleMaterial("Awan", CreateParticleTexture(true)));
        var main = clouds.main;
        main.loop = true;
        main.duration = 30f;
        main.maxParticles = 126;
        main.startLifetime = new ParticleSystem.MinMaxCurve(36f, 52f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(23f, 48f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.92f, 1f, 0.30f), new Color(1f, 1f, 1f, 0.59f));

        var shape = clouds.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(144f, 3f, 145f);
        var emission = clouds.emission;
        emission.rateOverTime = 2.5f;

        var drift = clouds.velocityOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.Local;
        drift.x = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        drift.y = new ParticleSystem.MinMaxCurve(0f, 0.03f);
        drift.z = new ParticleSystem.MinMaxCurve(0.04f, 0.23f);
        FadeParticles(clouds, 0.16f, 0.8f);
        clouds.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        return clouds;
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

    private ParticleSystem BuildAura(Transform portal)
    {
        var aura = Particles("Aura Portal", portal, new Vector3(0, 0.20f, 0.11f), sparkMaterial);
        var main = aura.main;
        main.loop = true;
        main.maxParticles = 96;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.72f, 1.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.3f, 2.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.34f);
        main.startColor = new ParticleSystem.MinMaxGradient(Teal, new Color(0.79f, 1f, 0.94f));
        var emission = aura.emission;
        emission.rateOverTime = 36f;
        var shape = aura.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(3.5f, 0.10f, 0.34f);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        FadeParticles(aura, 0.05f, 0.63f);
        return aura;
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

    private Texture2D CreateParticleTexture(bool cloud)
    {
        const int size = 96;
        var texture = Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
        texture.name = cloud ? "Tepi Awan" : "Tepi Kilauan";
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2(x, y) / (size - 1f);
            Vector2 point = (uv - Vector2.one * 0.5f) * 2f;
            float radial = 1f - point.magnitude;
            float alpha = Mathf.Clamp01(radial);
            if (cloud)
            {
                float noise = 0.66f * Mathf.PerlinNoise(uv.x * 7f, uv.y * 7f) +
                    0.34f * Mathf.PerlinNoise(uv.x * 18f + 14f, uv.y * 18f + 15f);
                alpha = Mathf.SmoothStep(0f, 1f, (alpha - 0.26f) * 1.5f + noise * 0.31f)
                    * Mathf.SmoothStep(0f, 1f, alpha * 3.4f);
            }
            else
            {
                alpha *= alpha;
            }
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private Material Surface(string name, Color color, float metallic, float smoothness, bool litAccent = false)
    {
        var surface = Own(new Material(litShader) { name = name, enableInstancing = true });
        surface.SetColor(BaseColorId, color);
        surface.SetFloat(MetallicId, metallic);
        surface.SetFloat(SmoothnessId, smoothness);
        if (litAccent)
        {
            surface.EnableKeyword("_EMISSION");
            surface.SetColor(EmissionColorId, color * 0.28f);
        }
        return surface;
    }

    private Material CoinMaterial(Material source)
    {
        var material = Own(new Material(source) { name = "Emas Cetak" });
        material.SetColor(BaseColorId, Color.white);
        material.SetTexture(BaseMapId, coinBaseMap);
        material.SetTexture(BumpMapId, coinNormalMap);
        material.SetFloat(MetallicId, 0.63f);
        material.SetFloat(SmoothnessId, 0.62f);
        material.SetFloat(BumpScaleId, 0.65f);
        material.EnableKeyword("_NORMALMAP");
        return material;
    }

    private Material Flat(string name, Color color)
    {
        var material = Own(new Material(unlitShader) { name = name, enableInstancing = true });
        material.SetColor(BaseColorId, color);
        return material;
    }

    private Material ParticleMaterial(string name, Texture2D texture)
    {
        var material = Own(new Material(particleShader) { name = name });
        material.SetTexture(BaseMapId, texture);
        return material;
    }

    private Material CreatePortalEnergyMaterial()
    {
        var shader = Shader.Find("Parkour/Portal Energy");
        if (shader == null) return null;
        return Own(new Material(shader) { name = "Energi Portal" });
    }

    private Material CreateSkylineWindowMaterial(ParkourLevelTheme theme)
    {
        var shader = Shader.Find("Parkour/Skyscraper Windows");
        if (shader == null) return null;
        var mat = Own(new Material(shader) { name = "Jendela Skyline", enableInstancing = true });
        mat.SetColor(WindowLitColorId, theme.WindowLitColor);
        mat.SetColor(WindowCoolColorId, theme.WindowCoolColor);
        return mat;
    }
}
