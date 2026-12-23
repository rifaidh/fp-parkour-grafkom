using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

public sealed partial class ParkourLevel : MonoBehaviour
{
    [SerializeField] private GameObject joystickPrefab = null;
    [SerializeField] private TMP_FontAsset hudFont = null;
    [SerializeField] private RenderTexture radarTexture = null;

    [SerializeField] private ParkourLayout[] sceneLayouts = System.Array.Empty<ParkourLayout>();

    public ParkourLayout GetSceneLayout(int level)
    {
        return level >= 1 && level <= sceneLayouts.Length ? sceneLayouts[level - 1] : null;
    }

    [SerializeField] private GameObject playerPrefab;

    private const float FallHeight = -20f;
    private Material runtimeSkybox;

    private Material sparkMaterial;
    private Material portalEnergyMaterial;

    private void Awake()
    {
        int currentLevel = ParkourLevelCatalog.CurrentLevel;
        var activeTheme = ParkourLevelCatalog.GetTheme(currentLevel);
        ParkourLayout layout = GetSceneLayout(currentLevel);
        foreach (var entry in sceneLayouts)
            if (entry != null) entry.gameObject.SetActive(entry == layout);

        if (layout == null)
        {
            Debug.LogError($"Hubungkan layout Level {currentLevel:00} dari Hierarchy pada Scene Layouts.", this);
            enabled = false;
            return;
        }

        sparkMaterial = layout.portalAura.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        portalEnergyMaterial = new Material(layout.portalEnergy);
        foreach (var renderer in layout.GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.sharedMaterial == layout.portalEnergy)
                renderer.sharedMaterial = portalEnergyMaterial;

        SetupLighting(activeTheme);
        if (layout.skylinePrefab != null)
        {
            var skyline = Instantiate(layout.skylinePrefab, transform);
            skyline.name = layout.skylinePrefab.name;
        }

        var clouds = layout.cloudPrefab != null ? Instantiate(layout.cloudPrefab, transform) : layout.clouds;
        if (clouds != null) clouds.name = "Lautan Awan";
        StartClouds(clouds);
        var radarLayer = LayerMask.NameToLayer("Minimap");
        Transform start = layout.spawn;

        if (playerPrefab == null)
        {
            Debug.LogError("Prefab player belum ditetapkan.", this);
            enabled = false;
            return;
        }

        var previewCamera = Camera.main;
        var player = Instantiate(playerPrefab, start.position, start.rotation);
        player.name = "Player";
        if (previewCamera != null) previewCamera.gameObject.SetActive(false);
        var camera = player.GetComponentInChildren<Camera>(true);
        camera.cullingMask &= ~(1 << radarLayer);

        var movement = player.GetComponent<PlayerController>();
        var score = player.GetComponent<PlayerScore>();
        score.Initialize(layout.coins.Length);
        var run = player.GetComponent<ParkourRun>();
        run.LevelNumber = currentLevel;
        run.LevelTitle = activeTheme.Title;
        run.InitialSpawn = start;
        run.FallHeight = FallHeight;
        run.Gate = layout.gate;
        run.PortalAura = layout.portalAura;
        run.PortalLight = layout.portalLight;
        run.PortalEnergyMaterial = portalEnergyMaterial;
        run.CoinSparkles = BuildCoinSparkles();

        var radar = Node("Minimap Camera", transform, new Vector3(start.position.x, 42f, start.position.z)).gameObject.AddComponent<Camera>();
        radar.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        radar.depth = -2;
        radar.orthographic = true;
        radar.orthographicSize = 22f;
        radar.nearClipPlane = 0.1f;
        radar.farClipPlane = 45f;
        radar.clearFlags = CameraClearFlags.SolidColor;
        radar.backgroundColor = new Color(0.035f, 0.085f, 0.12f);
        radar.allowHDR = false;
        radar.allowMSAA = false;
        radar.targetTexture = radarTexture;
        radar.gameObject.AddComponent<MinimapFollow>().player = player.transform;
        run.RadarCamera = radar;

        var ui = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        ui.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        hud = new ParkourHud(run, movement, hudFont, joystickPrefab, radarTexture);
        touchAvailable = TouchAvailable();
        run.Hud = hud;
        movement.BindTouch(hud.Joystick, hud.TouchLook);
        score.BindLabel(hud.ScoreLabel);
        player.SetActive(true);
    }

    private void Update()
    {
        // Touchscreen can appear or disappear when switching the Editor's device simulator.
        // Access is cached on the player so the level never needs to search the UI hierarchy.
        if (hud != null && touchAvailable != TouchAvailable())
        {
            touchAvailable = TouchAvailable();
            hud.UpdateInputMode();
        }
    }

    private ParkourHud hud;
    private bool touchAvailable;
    private static bool TouchAvailable() =>
        UnityEngine.Device.Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;

    private void OnDestroy()
    {
        if (originalSkybox != null)
            RenderSettings.skybox = originalSkybox;
        hud?.Dispose();
        if (runtimeSkybox != null) Destroy(runtimeSkybox);
        if (portalEnergyMaterial != null) Destroy(portalEnergyMaterial);
    }

    private static Transform Node(string name, Transform parent, Vector3 position)
    {
        Transform node = new GameObject(name).transform;
        node.SetParent(parent, false);
        node.localPosition = position;
        return node;
    }
}
