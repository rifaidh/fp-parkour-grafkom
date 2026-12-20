using UnityEngine;

public sealed class ParkourLevelTheme
{
    public readonly int LevelNumber;
    public readonly string Title;
    public readonly string Subtitle;
    public readonly Color SkyTint;
    public readonly Color GroundColor;
    public readonly Color FogColor;
    public readonly float FogDensity;
    public readonly Color SunColor;
    public readonly float SunIntensity;
    public readonly Vector3 SunEuler;
    public readonly Color AmbientSky;
    public readonly Color AmbientEquator;
    public readonly Color AmbientGround;
    public readonly Color SteelColor;
    public readonly Color TrimColor;
    public readonly Color AccentPrimary;
    public readonly Color AccentSecondary;
    public readonly Color RoofSurfaceColor;
    public readonly Color WindowLitColor;
    public readonly Color WindowCoolColor;
    public readonly float SweeperSpeed;
    public readonly float PlatformSpeed;
    public readonly float PlatformWait;

    public ParkourLevelTheme(
        int levelNumber, string title, string subtitle,
        Color skyTint, Color groundColor, Color fogColor, float fogDensity,
        Color sunColor, float sunIntensity, Vector3 sunEuler,
        Color ambientSky, Color ambientEquator, Color ambientGround,
        Color steelColor, Color trimColor, Color accentPrimary, Color accentSecondary,
        Color roofSurfaceColor, Color windowLitColor, Color windowCoolColor,
        float sweeperSpeed, float platformSpeed, float platformWait)
    {
        LevelNumber = levelNumber;
        Title = title;
        Subtitle = subtitle;
        SkyTint = skyTint;
        GroundColor = groundColor;
        FogColor = fogColor;
        FogDensity = fogDensity;
        SunColor = sunColor;
        SunIntensity = sunIntensity;
        SunEuler = sunEuler;
        AmbientSky = ambientSky;
        AmbientEquator = ambientEquator;
        AmbientGround = ambientGround;
        SteelColor = steelColor;
        TrimColor = trimColor;
        AccentPrimary = accentPrimary;
        AccentSecondary = accentSecondary;
        RoofSurfaceColor = roofSurfaceColor;
        WindowLitColor = windowLitColor;
        WindowCoolColor = windowCoolColor;
        SweeperSpeed = sweeperSpeed;
        PlatformSpeed = platformSpeed;
        PlatformWait = platformWait;
    }
}

public static class ParkourLevelCatalog
{
    public const int MaxLevel = 5;
    public static int CurrentLevel { get; set; } = 1;
    public static bool IsThirdPerson { get; set; } = false;

    public static void SetLevel(int level)
    {
        CurrentLevel = Mathf.Clamp(level, 1, MaxLevel);
    }

    public static ParkourLevelTheme GetTheme(int level)
    {
        switch (Mathf.Clamp(level, 1, MaxLevel))
        {
            case 2:
                return new ParkourLevelTheme(
                    2, "MENARA BAJA", "Ritme palang & platform cepat",
                    new Color(0.46f, 0.66f, 0.84f), new Color(0.55f, 0.64f, 0.72f),
                    new Color(0.69f, 0.78f, 0.86f), 0.0115f,
                    new Color(1.0f, 0.96f, 0.90f), 1.6f, new Vector3(58f, -24f, 0f),
                    new Color(0.68f, 0.80f, 0.92f), new Color(0.36f, 0.48f, 0.56f), new Color(0.18f, 0.25f, 0.30f),
                    new Color(0.11f, 0.16f, 0.20f), new Color(0.52f, 0.58f, 0.62f),
                    new Color(0.98f, 0.62f, 0.14f), new Color(0.18f, 0.82f, 0.72f),
                    new Color(0.42f, 0.46f, 0.50f),
                    new Color(1.0f, 0.88f, 0.64f), new Color(0.45f, 0.78f, 0.92f),
                    92f, 3.35f, 1.55f);

            case 3:
                return new ParkourLevelTheme(
                    3, "SENJA TEMBAGA", "Elevasi ganda & bounce beruntun",
                    new Color(0.84f, 0.56f, 0.40f), new Color(0.44f, 0.36f, 0.34f),
                    new Color(0.82f, 0.62f, 0.48f), 0.0125f,
                    new Color(1.0f, 0.76f, 0.52f), 1.55f, new Vector3(22f, -52f, 0f),
                    new Color(0.86f, 0.64f, 0.48f), new Color(0.48f, 0.36f, 0.32f), new Color(0.22f, 0.17f, 0.16f),
                    new Color(0.14f, 0.12f, 0.13f), new Color(0.62f, 0.54f, 0.49f),
                    new Color(0.95f, 0.47f, 0.22f), new Color(0.98f, 0.82f, 0.36f),
                    new Color(0.40f, 0.36f, 0.34f),
                    new Color(1.0f, 0.78f, 0.46f), new Color(0.94f, 0.62f, 0.42f),
                    104f, 3.7f, 1.35f);

            case 4:
                return new ParkourLevelTheme(
                    4, "LANGIT KELABU", "Jalur zig-zag & platform ganda",
                    new Color(0.38f, 0.48f, 0.58f), new Color(0.30f, 0.38f, 0.44f),
                    new Color(0.50f, 0.58f, 0.66f), 0.0145f,
                    new Color(0.84f, 0.90f, 0.98f), 1.25f, new Vector3(48f, 30f, 0f),
                    new Color(0.50f, 0.60f, 0.70f), new Color(0.28f, 0.35f, 0.42f), new Color(0.12f, 0.16f, 0.20f),
                    new Color(0.10f, 0.14f, 0.18f), new Color(0.50f, 0.56f, 0.62f),
                    new Color(0.92f, 0.58f, 0.18f), new Color(0.32f, 0.86f, 0.90f),
                    new Color(0.34f, 0.39f, 0.44f),
                    new Color(0.96f, 0.86f, 0.62f), new Color(0.48f, 0.82f, 0.94f),
                    118f, 4.1f, 1.15f);

            case 5:
                return new ParkourLevelTheme(
                    5, "CAKRAWALA AKHIR", "Ujian puncak lima tahap",
                    new Color(0.22f, 0.30f, 0.44f), new Color(0.18f, 0.22f, 0.28f),
                    new Color(0.28f, 0.34f, 0.44f), 0.0115f,
                    new Color(1.0f, 0.84f, 0.64f), 1.15f, new Vector3(16f, -68f, 0f),
                    new Color(0.34f, 0.44f, 0.58f), new Color(0.22f, 0.28f, 0.38f), new Color(0.10f, 0.13f, 0.18f),
                    new Color(0.08f, 0.11f, 0.16f), new Color(0.46f, 0.52f, 0.58f),
                    new Color(1.0f, 0.68f, 0.22f), new Color(0.24f, 0.96f, 0.78f),
                    new Color(0.28f, 0.32f, 0.38f),
                    new Color(1.0f, 0.82f, 0.48f), new Color(0.40f, 0.78f, 0.96f),
                    132f, 4.45f, 0.95f);

            default:
                return new ParkourLevelTheme(
                    1, "PAGI BETONAN", "Kumpulkan koin untuk 3 bintang",
                    new Color(0.53f, 0.69f, 0.80f), new Color(0.52f, 0.61f, 0.70f),
                    new Color(0.66f, 0.76f, 0.82f), 0.013f,
                    new Color(1.0f, 0.92f, 0.80f), 1.45f, new Vector3(44f, -38f, 0f),
                    new Color(0.62f, 0.75f, 0.88f), new Color(0.31f, 0.44f, 0.53f), new Color(0.16f, 0.24f, 0.32f),
                    new Color(0.09f, 0.17f, 0.22f), new Color(0.45f, 0.59f, 0.64f),
                    new Color(1.0f, 0.55f, 0.12f), new Color(0.22f, 1.0f, 0.78f),
                    new Color(0.44f, 0.48f, 0.52f),
                    new Color(1.0f, 0.84f, 0.55f), new Color(0.35f, 0.78f, 0.88f),
                    72f, 2.65f, 2.2f);
        }
    }
}
