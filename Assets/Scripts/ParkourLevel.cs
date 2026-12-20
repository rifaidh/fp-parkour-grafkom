using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

public sealed partial class ParkourLevel : MonoBehaviour
{
    [SerializeField] private GameObject buildingPrefab = null;
    [SerializeField] private GameObject[] coins = System.Array.Empty<GameObject>();
    [SerializeField] private GameObject joystickPrefab = null;
    [SerializeField] private TMP_FontAsset hudFont = null;
    [SerializeField] private RenderTexture radarTexture = null;
    [SerializeField] private RuntimeAnimatorController gateController = null;
    [SerializeField] private Shader litShader = null;
    [SerializeField] private Shader unlitShader = null;
    [SerializeField] private Shader particleShader = null;
    [SerializeField] private Transform[] rooftops = System.Array.Empty<Transform>();

    private const float RoofHeight = 0.5f;
    private const float FallHeight = -20f;
    private static readonly Color Warm = new(1f, 0.72f, 0.30f);
    private static readonly Color Teal = new(0.22f, 1f, 0.78f);
    private readonly List<Object> generatedAssets = new();

    private Material steel;
    private Material trim;
    private Material amber;
    private Material mint;
    private Material mapRoof;
    private Material mapCoin;
    private Material mapPlatform;
    private Material coinMetal;
    private Material sparkMaterial;
    private Material portalEnergyMaterial;
    private Material skylineWindowMaterial;
    private Material roofSurfaceMaterial;
    private AmbientWorldMotion ambientMotion;
    private ParkourLevelTheme activeTheme;
    private GameObject[] activeCoins = System.Array.Empty<GameObject>();
    private Transform[] activeRooftops = System.Array.Empty<Transform>();
    private int radarLayer;

    private static Mesh cubeMesh;
    private static Mesh cylinderMesh;
    private static Mesh quadMesh;

    private void Awake()
    {
        if (rooftops == null || rooftops.Length < 4)
        {
            Debug.LogError("ParkourLevel memerlukan minimal 4 rooftop pada Inspector.", this);
            enabled = false;
            return;
        }

        int currentLevel = ParkourLevelCatalog.CurrentLevel;
        activeTheme = ParkourLevelCatalog.GetTheme(currentLevel);
        ambientMotion = gameObject.AddComponent<AmbientWorldMotion>();

        radarLayer = LayerMask.NameToLayer("Minimap");
        steel = Surface("Baja", activeTheme.SteelColor, 0.48f, 0.48f);
        trim = Surface("Trim Beton", activeTheme.TrimColor, 0.12f, 0.25f);
        amber = Surface("Penanda Amber", activeTheme.AccentPrimary, 0.17f, 0.44f, true);
        mint = Surface("Penanda Toska", activeTheme.AccentSecondary, 0.18f, 0.55f, true);
        roofSurfaceMaterial = Surface("Permukaan Atap", activeTheme.RoofSurfaceColor, 0.08f, 0.28f);
        mapRoof = Flat("Atap Radar", new Color(0.19f, 0.33f, 0.4f));
        mapCoin = Flat("Koin Radar", new Color(1f, 0.84f, 0.16f));
        mapPlatform = Flat("Platform Radar", activeTheme.AccentSecondary);
        sparkMaterial = ParticleMaterial("Kilauan", CreateParticleTexture(false));
        portalEnergyMaterial = CreatePortalEnergyMaterial();
        skylineWindowMaterial = CreateSkylineWindowMaterial(activeTheme);

        SetupAtmosphere(activeTheme);
        BuildCity(currentLevel);
        BuildAmbientDrones();

        Animator gate;
        ParticleSystem aura;
        Light portalLight;
        Transform start;

        if (currentLevel == 1)
        {
            activeRooftops = rooftops;
            activeCoins = coins ?? System.Array.Empty<GameObject>();
            string[] names = { "MULAI", "PALANG", "BOUNCE", "PORTAL" };
            for (int index = 0; index < activeRooftops.Length; index++)
                DecorateRoof(activeRooftops[index], index, names[index]);

            BuildCoins(activeCoins);
            BuildSweeper(activeRooftops[1], activeTheme.SweeperSpeed);
            BuildPlatform(activeRooftops[1], activeRooftops[2], activeTheme.PlatformSpeed, activeTheme.PlatformWait);
            BuildBouncePad(activeRooftops[2]);
            BuildCheckpoints(activeRooftops, 1, 2);
            gate = BuildPortal(activeRooftops[3], out aura, out portalLight);
            start = Node("Titik Mulai", activeRooftops[0], new Vector3(0f, RoofHeight + 0.08f, -4.6f));
        }
        else
        {
            BuildProceduralLevel(currentLevel, activeTheme, out gate, out aura, out portalLight, out start);
        }

        MakeTrigger("Fall Kill Zone", transform, new Vector3(0f, FallHeight - 1f, 45f),
            new Vector3(360f, 2f, 420f), ParkourTrigger.Action.Fall);

        var player = new GameObject("Player");
        player.SetActive(false);
        player.tag = "Player";
        player.transform.SetPositionAndRotation(start.position, start.rotation);
        var controller = player.AddComponent<CharacterController>();
        controller.center = new Vector3(0, 0.87f, 0);
        controller.height = 1.74f;
        controller.radius = 0.30f;
        controller.skinWidth = 0.035f;
        controller.stepOffset = 0.25f;
        controller.minMoveDistance = 0f;

        Camera camera = Node("Main Camera", player.transform, new Vector3(0, 1.61f, 0)).gameObject.AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.nearClipPlane = 0.04f;
        camera.farClipPlane = 210f;
        camera.fieldOfView = 72f;
        camera.cullingMask &= ~(1 << radarLayer);
        camera.gameObject.AddComponent<AudioListener>();

        var movement = player.AddComponent<PlayerController>();
        BuildPlayerAvatar(player.transform, movement);
        var score = player.AddComponent<PlayerScore>();
        score.Initialize(activeCoins.Length);
        var run = player.AddComponent<ParkourRun>();
        run.LevelNumber = currentLevel;
        run.LevelTitle = activeTheme.Title;
        run.InitialSpawn = start;
        run.FallHeight = FallHeight;
        run.Gate = gate;
        run.PortalAura = aura;
        run.PortalLight = portalLight;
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
        radar.cullingMask = 1 << radarLayer;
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

    private void BuildPlayerAvatar(Transform player, PlayerController movement)
    {
        var avatar = Node("Avatar Runner", player, Vector3.zero);

        // Torso & glowing futuristic pack
        Box("Badan", avatar, new Vector3(0f, 1.02f, 0f), new Vector3(0.46f, 0.58f, 0.28f), steel);
        Box("Aksen Dada", avatar, new Vector3(0f, 1.12f, 0.145f), new Vector3(0.30f, 0.10f, 0.03f), mint);
        Box("Ransel", avatar, new Vector3(0f, 1.06f, -0.17f), new Vector3(0.28f, 0.34f, 0.12f), trim);
        Box("Strip Punggung", avatar, new Vector3(0f, 1.06f, -0.235f), new Vector3(0.14f, 0.22f, 0.02f), mint);

        // Head & visor
        Box("Kepala", avatar, new Vector3(0f, 1.50f, 0f), new Vector3(0.30f, 0.30f, 0.30f), trim);
        Box("Visor", avatar, new Vector3(0f, 1.52f, 0.155f), new Vector3(0.24f, 0.10f, 0.03f), amber);

        // Articulated arms & legs (pivots at shoulder/hip)
        var leftArm = Node("Lengan Kiri", avatar, new Vector3(-0.30f, 1.24f, 0f));
        Box("Bahu Kiri", leftArm, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.46f, 0.14f), steel);

        var rightArm = Node("Lengan Kanan", avatar, new Vector3(0.30f, 1.24f, 0f));
        Box("Bahu Kanan", rightArm, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.46f, 0.14f), steel);

        var leftLeg = Node("Kaki Kiri", avatar, new Vector3(-0.12f, 0.72f, 0f));
        Box("Tungkai Kiri", leftLeg, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.18f), steel);
        Box("Sepatu Kiri", leftLeg, new Vector3(0f, -0.66f, 0.05f), new Vector3(0.17f, 0.10f, 0.26f), trim);

        var rightLeg = Node("Kaki Kanan", avatar, new Vector3(0.12f, 0.72f, 0f));
        Box("Tungkai Kanan", rightLeg, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.18f), steel);
        Box("Sepatu Kanan", rightLeg, new Vector3(0f, -0.66f, 0.05f), new Vector3(0.17f, 0.10f, 0.26f), trim);

        movement.BindAvatar(avatar, leftLeg, rightLeg, leftArm, rightArm);
    }

    private void BuildCity(int levelSeedOffset)
    {
        var city = Node("Skyline", transform, Vector3.zero);
        var random = new System.Random(841 + levelSeedOffset * 97);
        for (int row = 0; row < 8; row++)
        for (int lane = -4; lane <= 4; lane++)
        {
            if (Mathf.Abs(lane) <= 1 && row >= 0 && row < 6) continue;
            float x = lane * 20f + (float)random.NextDouble() * 7f;
            float z = row * 19f - 22f + (float)random.NextDouble() * 8f;
            float height = -7f - (float)random.NextDouble() * 28f;
            var tower = Instantiate(buildingPrefab, city);
            tower.name = "Menara Skyline";
            tower.transform.localPosition = new Vector3(x, height, z);
            tower.transform.localRotation = Quaternion.Euler(0, lane * 3f, 0);
            float width = 0.68f + (float)random.NextDouble() * 0.54f;
            tower.transform.localScale = new Vector3(width, 0.78f, width);
            foreach (var collider in tower.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            if (skylineWindowMaterial != null)
            {
                foreach (var renderer in tower.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = skylineWindowMaterial;
            }
            if (row % 2 == 0)
            {
                Box("Penthouse", tower.transform, new Vector3(-2.5f, 1.6f, 1f), new Vector3(5f, 2.2f, 4f), steel);
                if (lane % 2 == 0)
                {
                    // Tall skyline mast with pulsing aviation warning beacon
                    Box("Antena", tower.transform, new Vector3(1.5f, 4.2f, -1f), new Vector3(0.28f, 6.5f, 0.28f), steel);
                    var lamp = Point("Beacon Antena", tower.transform, new Vector3(1.5f, 7.6f, -1f), activeTheme.AccentPrimary, 2.2f, 10f);
                    ambientMotion.RegisterBeacon(lamp, 2.2f, 1.8f + (float)random.NextDouble() * 1.2f, (float)random.NextDouble() * 6.28f);
                }
            }
        }
    }

    private void BuildAmbientDrones()
    {
        var group = Node("Drones", transform, Vector3.zero);
        for (int i = 0; i < 3; i++)
        {
            var drone = Node($"Sky Drone {i + 1}", group, Vector3.zero);
            Box("Rangka Drone", drone, Vector3.zero, new Vector3(0.75f, 0.16f, 1.15f), steel);
            Box("Lampu Depan", drone, new Vector3(0f, 0f, 0.60f), new Vector3(0.45f, 0.08f, 0.06f), mint);
            Box("Lampu Belakang", drone, new Vector3(0f, 0f, -0.60f), new Vector3(0.35f, 0.08f, 0.06f), amber);
            float altitude = 11f + i * 5.5f;
            float rx = 20f + i * 9f;
            float rz = 26f + i * 11f;
            ambientMotion.RegisterDrone(drone, new Vector3((i - 1) * 8f, altitude, 28f + i * 14f), rx, rz, 0.14f + i * 0.04f, i * 2.1f, 0.9f);
        }
    }

    private void BuildProceduralLevel(int level, ParkourLevelTheme theme,
        out Animator gate, out ParticleSystem aura, out Light portalLight, out Transform start)
    {
        // Hide Level 1 scene rooftops & coins without destroying them
        foreach (var r in rooftops)
            if (r != null) r.gameObject.SetActive(false);
        GameObject coinTemplate = null;
        if (coins != null)
        {
            foreach (var c in coins)
            {
                if (c != null)
                {
                    if (coinTemplate == null) coinTemplate = c;
                    c.SetActive(false);
                }
            }
        }

        var levelRoot = Node($"Level {level:00} - {theme.Title}", transform, Vector3.zero);

        Vector3[] positions;
        string[] labels;
        int[] sweeperIndices;
        int[] bounceIndices;
        int[] platformPairs; // pairs: fromIdx, toIdx
        int[] checkpointIndices;

        switch (level)
        {
            case 2:
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(0f, 0.6f, 16.2f),
                    new Vector3(0f, 0.8f, 39.2f),
                    new Vector3(0f, 5.2f, 55.2f),
                    new Vector3(0f, 5.2f, 71.2f)
                };
                labels = new[] { "MULAI", "PALANG", "PLATFORM", "BOUNCE", "PORTAL" };
                sweeperIndices = new[] { 1, 3 };
                bounceIndices = new[] { 2 };
                platformPairs = new[] { 1, 2 };
                checkpointIndices = new[] { 2, 3 };
                break;

            case 3:
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(-7.5f, 0.5f, 16.0f),
                    new Vector3(7.5f, 1.0f, 34.0f),
                    new Vector3(0f, 5.8f, 52.0f),
                    new Vector3(0f, 10.6f, 68.2f)
                };
                labels = new[] { "MULAI", "MIRING", "SENJA", "BOUNCE", "PORTAL" };
                sweeperIndices = new[] { 1, 2, 3 };
                bounceIndices = new[] { 2, 3 };
                platformPairs = new[] { 0, 1 };
                checkpointIndices = new[] { 2, 3 };
                break;

            case 4:
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(8f, 0.5f, 17f),
                    new Vector3(-8f, 0.9f, 38f),
                    new Vector3(0f, 5.6f, 54f),
                    new Vector3(8f, 5.8f, 75f),
                    new Vector3(0f, 10.4f, 92f)
                };
                labels = new[] { "MULAI", "ZIG-ZAG", "CROSSING", "BOUNCE", "DUAL", "PORTAL" };
                sweeperIndices = new[] { 1, 4 };
                bounceIndices = new[] { 2, 4 };
                platformPairs = new[] { 1, 2, 3, 4 };
                checkpointIndices = new[] { 2, 4 };
                break;

            default: // Level 5
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(-9f, 0.6f, 17f),
                    new Vector3(9f, 1.2f, 38f),
                    new Vector3(0f, 6.0f, 56f),
                    new Vector3(0f, 6.4f, 79f),
                    new Vector3(0f, 11.4f, 96f)
                };
                labels = new[] { "MULAI", "SPRINT", "GAUNTLET", "ORBIT", "PUNCAK", "PORTAL" };
                sweeperIndices = new[] { 1, 2, 3, 4 };
                bounceIndices = new[] { 2, 4 };
                platformPairs = new[] { 0, 1, 3, 4 };
                checkpointIndices = new[] { 2, 3, 4 };
                break;
        }

        activeRooftops = new Transform[positions.Length];
        var coinList = new System.Collections.Generic.List<GameObject>();

        for (int i = 0; i < positions.Length; i++)
        {
            var roof = CreateProceduralRoof($"Rooftop {i + 1:00}", levelRoot, positions[i]);
            activeRooftops[i] = roof;
            DecorateRoof(roof, i, labels[i]);

            // Place a coin on every rooftop except the very last (or put one right before the portal)
            if (coinTemplate != null)
            {
                var c = Instantiate(coinTemplate, roof);
                c.name = $"Coin {i + 1:00}";
                float coinZ = (i == positions.Length - 1) ? -2.2f : (i == 0 ? 1.5f : 0.2f);
                float coinX = (i % 2 == 0) ? 0f : (i % 4 == 1 ? -1.4f : 1.4f);
                c.transform.localPosition = new Vector3(coinX, RoofHeight + 1.15f, coinZ);
                c.SetActive(true);
                coinList.Add(c);
            }
        }

        activeCoins = coinList.ToArray();
        BuildCoins(activeCoins);

        foreach (int idx in sweeperIndices)
            if (idx < activeRooftops.Length)
                BuildSweeper(activeRooftops[idx], theme.SweeperSpeed + idx * 5f);

        for (int p = 0; p + 1 < platformPairs.Length; p += 2)
            BuildPlatform(activeRooftops[platformPairs[p]], activeRooftops[platformPairs[p + 1]], theme.PlatformSpeed, theme.PlatformWait);

        foreach (int idx in bounceIndices)
            if (idx < activeRooftops.Length)
                BuildBouncePad(activeRooftops[idx]);

        BuildCheckpoints(activeRooftops, checkpointIndices);

        gate = BuildPortal(activeRooftops[activeRooftops.Length - 1], out aura, out portalLight);
        start = Node("Titik Mulai", activeRooftops[0], new Vector3(0f, RoofHeight + 0.08f, -4.4f));
    }

    private Transform CreateProceduralRoof(string name, Transform parent, Vector3 position)
    {
        var roof = Node(name, parent, position);
        // Main walkable slab (top surface at local y = RoofHeight = 0.5f)
        Box("Dek Atap", roof, new Vector3(0f, 0f, 0f), new Vector3(12f, 1.0f, 12f), roofSurfaceMaterial, true);
        // Tall skyscraper shaft extending into the cloud floor
        Box("Struktur Menara", roof, new Vector3(0f, -16f, 0f), new Vector3(11.6f, 31f, 11.6f),
            skylineWindowMaterial != null ? skylineWindowMaterial : steel, false);
        return roof;
    }

    private void DecorateRoof(Transform roof, int index, string zone)
    {
        var details = Node("Perlengkapan Atap", roof, Vector3.zero);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 5.76f;
            Box("Pagar Samping", details, new Vector3(x, 1.17f, 0), new Vector3(0.12f, 0.15f, 11.9f), steel);
            Box("Batas Atap", details, new Vector3(x, 0.57f, 0), new Vector3(0.27f, 0.14f, 12.15f), trim, true);
            for (int post = -2; post <= 2; post++)
                Box("Tiang Pagar", details, new Vector3(x, 0.88f, post * 2.8f), new Vector3(0.13f, 0.79f, 0.12f), steel, true);

            for (int edge = -1; edge <= 1; edge += 2)
            {
                Box("Marka Lompatan", details, new Vector3(side * 2.75f, 0.516f, edge * 5.98f),
                    new Vector3(3.0f, 0.027f, 0.22f), amber);
                Box("Lampu Sudut", details, new Vector3(x, 1.31f, edge * 5.63f), new Vector3(0.34f, 0.13f, 0.34f), amber);
            }

            Box("Lintel", details, new Vector3(x, -0.6f, 0), new Vector3(0.34f, 0.48f, 12.15f), trim);
        }

        for (int edge = -1; edge <= 1; edge += 2)
            Box("Lis Fasad", details, new Vector3(0, -0.6f, 6.06f * edge), new Vector3(12.1f, 0.48f, 0.28f), trim);

        AddVent(details, roof, new Vector3(index == 1 ? -4.65f : 4.2f, RoofHeight, index == 0 ? -2.4f : 3.3f));
        AddVent(details, roof, new Vector3(index == 1 ? 4.65f : -4.4f, RoofHeight, -1.8f));

        // Subtle rooftop antenna beacon for silhouette depth
        var mast = Node("Antena Atap", roof, new Vector3(4.9f, RoofHeight, -4.9f));
        Box("Tiang Antena", mast, new Vector3(0f, 1.8f, 0f), new Vector3(0.08f, 3.6f, 0.08f), steel);
        var mastLight = Point("Beacon Atap", mast, new Vector3(0f, 3.7f, 0f), activeTheme.AccentPrimary, 1.4f, 5.5f);
        ambientMotion.RegisterBeacon(mastLight, 1.4f, 2.4f, index * 1.1f);

        for (int mark = -1; mark <= 1; mark += 2)
        {
            var stripe = Box("Arah Rute", details, new Vector3(mark * 0.29f, 0.519f, 4.86f), new Vector3(0.14f, 0.026f, 0.83f), mint);
            stripe.transform.localRotation = Quaternion.Euler(0, mark * 43f, 0);
        }

        Sign(details, new Vector3(-4.66f, 1.95f, index == 1 ? -4.7f : 0.8f), $"{index + 1:00}   {zone}");
        var radarTile = Box("Siluet Radar", details, new Vector3(0, 21f - roof.position.y, 0), new Vector3(12.4f, 0.08f, 12.4f), mapRoof);
        radarTile.layer = radarLayer;
        StaticBatchingUtility.Combine(details.gameObject);
    }

    private void AddVent(Transform parent, Transform dynamicParent, Vector3 place)
    {
        var vent = Node("Unit Ventilasi", parent, place);
        Box("Kaki Ventilasi", vent, new Vector3(0, 0.10f, 0), new Vector3(1.22f, 0.20f, 1.72f), steel, true);
        Box("Badan Ventilasi", vent, new Vector3(0, 0.59f, 0), new Vector3(1.38f, 0.82f, 1.94f), trim, true);
        for (int row = 0; row < 5; row++)
            Box("Kisi Udara", vent, new Vector3(0, 0.36f + row * 0.105f, -0.98f), new Vector3(1.02f, 0.05f, 0.025f), steel);
        Cylinder("Tutup Kipas", vent, new Vector3(0, 1.02f, -0.44f), new Vector3(0.84f, 0.035f, 0.84f), steel);
        Cylinder("Tutup Kipas", vent, new Vector3(0, 1.02f, 0.44f), new Vector3(0.84f, 0.035f, 0.84f), steel);

        // Spinning fan blades kept outside static batching
        for (int side = -1; side <= 1; side += 2)
        {
            var fan = Node("Kipas AC", dynamicParent, place + new Vector3(0f, 1.05f, side * 0.44f));
            Box("Bilah 1", fan, Vector3.zero, new Vector3(0.72f, 0.025f, 0.10f), trim);
            Box("Bilah 2", fan, Vector3.zero, new Vector3(0.10f, 0.025f, 0.72f), trim);
            ambientMotion.RegisterFan(fan, side > 0 ? 185f : -145f);
        }
    }

    private void BuildCoins(GameObject[] targetCoins)
    {
        foreach (var coin in targetCoins)
        {
            if (coin == null) continue;
            coin.GetComponentInChildren<ScoreCollectible>().BindRoot(coin);
            Kinematic(coin);

            var icon = coin.transform.Find("MinimapIcon");
            if (icon != null)
            {
                icon.position = new Vector3(icon.position.x, 22.2f, icon.position.z);
                icon.localScale = Vector3.one * 1.55f;
                icon.gameObject.layer = radarLayer;
                var iconRenderer = icon.GetComponent<Renderer>();
                iconRenderer.sharedMaterial = mapCoin;
                iconRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (var mesh in coin.GetComponentsInChildren<MeshRenderer>())
            {
                if (mesh.transform == icon) continue;
                if (coinMetal == null) coinMetal = CoinMaterial(mesh.sharedMaterial);
                mesh.sharedMaterial = coinMetal;
            }

            Point("Cahaya Koin", coin.transform, new Vector3(0, 0.48f, 0), Warm, 2.4f, 4.6f);
        }
    }

    private void BuildSweeper(Transform roof, float speedDegrees)
    {
        var axle = Node("Palang Berputar", roof, new Vector3(0, 1.18f, -0.55f));
        Cylinder("Dudukan Palang", roof, new Vector3(0, 0.78f, -0.55f), new Vector3(0.84f, 0.30f, 0.84f), steel);
        Cylinder("Tutup Poros", axle, new Vector3(0, 0.17f, 0), new Vector3(0.8f, 0.12f, 0.8f), amber);
        var bar = Box("Lengan Palang", axle, Vector3.zero, new Vector3(8.9f, 0.32f, 0.34f), steel);
        var trigger = axle.gameObject.AddComponent<BoxCollider>();
        trigger.size = bar.transform.localScale;
        trigger.isTrigger = true;
        Kinematic(axle.gameObject).interpolation = RigidbodyInterpolation.Interpolate;
        axle.gameObject.AddComponent<ParkourTrigger>().Effect = ParkourTrigger.Action.Hazard;
        var sweeper = axle.gameObject.AddComponent<ParkourSweeper>();
        sweeper.DegreesPerSecond = speedDegrees;

        for (int band = -4; band <= 4; band++)
            Box("Pita Peringatan", axle, new Vector3(band, 0.005f, 0), new Vector3(0.43f, 0.335f, 0.36f), amber);
    }

    private void BuildPlatform(Transform from, Transform to, float speed, float waitTime)
    {
        Vector3 dir = (to.position - from.position);
        dir.y = 0f;
        Vector3 norm = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        var start = Node("Dock A", from, new Vector3(norm.x * 8.4f, 0.26f, norm.z * 8.4f));
        var end = Node("Dock B", to, new Vector3(-norm.x * 8.4f, 0.26f, -norm.z * 8.4f));
        var platform = Node("Moving Platform", transform, start.position);
        var collider = platform.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(4.25f, 0.47f, 4.85f);
        Kinematic(platform.gameObject);

        var movement = platform.gameObject.AddComponent<MovingPlatform>();
        movement.pointA = start;
        movement.pointB = end;
        movement.speed = speed;
        movement.waitTime = waitTime;

        Box("Badan Platform", platform, Vector3.zero, collider.size, steel);
        Box("Permukaan Platform", platform, new Vector3(0, 0.228f, 0), new Vector3(3.9f, 0.029f, 4.45f), trim);
        for (int side = -1; side <= 1; side += 2)
            Box("Strip Platform", platform, new Vector3(side * 2.03f, 0.242f, 0), new Vector3(0.12f, 0.041f, 4.83f), mint);
        Box("Platform Radar", platform, new Vector3(0, 21.5f - platform.position.y, 0), new Vector3(4.25f, 0.1f, 4.85f),
            mapPlatform).layer = radarLayer;
        Sign(from, new Vector3(-2.85f, 1.37f, 4.2f), "TUNGGU PLATFORM");
    }

    private void BuildBouncePad(Transform roof)
    {
        var pad = Node("Bounce Pad", roof, new Vector3(0, RoofHeight, 5.12f));
        Cylinder("Dasar Trampolin", pad, new Vector3(0, 0.086f, 0), new Vector3(2.7f, 0.10f, 2.12f), steel);
        var padTop = Cylinder("Atas Trampolin", pad, new Vector3(0, 0.205f, 0), new Vector3(2.5f, 0.065f, 1.99f), mint);
        Cylinder("Area Pijakan", padTop.transform, new Vector3(0, 0.55f, 0), new Vector3(0.72f, 0.30f, 0.74f), steel);
        var bounce = MakeTrigger("Sensor Trampolin", pad, new Vector3(0, 0.325f, 0), new Vector3(2.25f, 0.65f, 1.65f),
            ParkourTrigger.Action.Bounce);
        bounce.PadTop = padTop.transform;
        Sign(roof, new Vector3(-2.9f, 1.35f, 3.85f), "INJAK BOUNCE PAD");
    }

    private void BuildCheckpoints(Transform[] targetRoofs, params int[] indices)
    {
        for (int i = 0; i < indices.Length; i++)
        {
            int roofIdx = indices[i];
            if (roofIdx < 0 || roofIdx >= targetRoofs.Length) continue;
            var roof = targetRoofs[roofIdx];
            float z = (i % 2 == 0) ? 4.4f : -4.4f;
            var trigger = MakeTrigger($"Checkpoint {i + 1}", roof, new Vector3(0, 1.05f, z),
                new Vector3(10.3f, 1.1f, 1.35f), ParkourTrigger.Action.Checkpoint);
            trigger.Spawn = Node("Titik Respawn", roof, new Vector3(0, RoofHeight + 0.08f, z - 0.25f));
            trigger.CheckpointNumber = i + 1;
            Box("Marka Checkpoint", roof, new Vector3(0, 0.522f, z), new Vector3(5.6f, 0.03f, 0.17f), mint);
            Point("Cahaya Checkpoint", roof, new Vector3(0, 1.2f, z), Warm, 1.7f, 4.2f);
        }
    }

    private Animator BuildPortal(Transform roof, out ParticleSystem aura, out Light beacon)
    {
        var portal = Node("Portal Finish", roof, new Vector3(0, RoofHeight, 3.45f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box("Tiang Portal", portal, new Vector3(side * 2.2f, 1.8f, 0), new Vector3(0.48f, 3.6f, 0.60f), steel, true);
            Box("Strip Cahaya", portal, new Vector3(side * 2.18f, 1.8f, -0.32f), new Vector3(0.10f, 3.45f, 0.12f), mint);
            Box("Sekat Rooftop", portal, new Vector3(side * 4.05f, 1.45f, 0), new Vector3(3.24f, 2.9f, 0.25f), steel, true);
        }

        Box("Balok Portal", portal, new Vector3(0, 3.6f, 0), new Vector3(4.85f, 0.44f, 0.60f), steel, true);
        Sign(portal, new Vector3(0, 3.58f, -0.32f), "P O R T A L", false);
        Box("Ambang Finish", portal, new Vector3(0, 0.055f, 0.19f), new Vector3(4.1f, 0.09f, 0.85f), mint);
        var gate = Node("Gate Lift", portal, Vector3.zero);
        Box("Daun Gerbang", gate, new Vector3(0, 1.52f, 0), new Vector3(3.95f, 3.04f, 0.36f), steel, true);
        for (int slat = 1; slat <= 8; slat++)
            Box("Panel Gerbang", gate, new Vector3(0, slat * 0.34f, -0.196f), new Vector3(3.72f, 0.08f, 0.038f), amber);
        Sign(gate, new Vector3(0, 1.45f, -0.24f), "BUTUH 4 KOIN", false);
        Kinematic(gate.gameObject);
        var animator = portal.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = gateController;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        MakeTrigger("Sensor Gerbang", portal, new Vector3(0, 1.05f, -0.87f), new Vector3(3.8f, 2.1f, 0.95f),
            ParkourTrigger.Action.PortalApproach);
        MakeTrigger("Garis Finish", portal, new Vector3(0, 1.1f, 1.05f), new Vector3(3.4f, 2.2f, 1.15f), ParkourTrigger.Action.Portal);

        beacon = Point("Lampu Portal", portal, new Vector3(0, 2.92f, -0.36f), Warm, 4.2f, 7f);
        if (portalEnergyMaterial != null)
        {
            var energy = Shape(PrimitiveType.Quad, "Energi Portal", portal, new Vector3(0, 1.75f, 0.25f),
                new Vector3(3.9f, 3.35f, 1f), portalEnergyMaterial, false);
            energy.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        aura = BuildAura(portal);
        return animator;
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
        hud = null;
        for (int index = generatedAssets.Count - 1; index >= 0; index--)
        {
            if (generatedAssets[index] != null)
                Destroy(generatedAssets[index]);
        }
        generatedAssets.Clear();
    }

    private static ParkourTrigger MakeTrigger(string name, Transform parent, Vector3 position, Vector3 size, ParkourTrigger.Action effect)
    {
        var trigger = Node(name, parent, position).gameObject;
        var box = trigger.AddComponent<BoxCollider>();
        box.size = size;
        box.isTrigger = true;
        Kinematic(trigger);
        var behavior = trigger.AddComponent<ParkourTrigger>();
        behavior.Effect = effect;
        return behavior;
    }

    private static Rigidbody Kinematic(GameObject item)
    {
        var body = item.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        return body;
    }

    private static Transform Node(string name, Transform parent, Vector3 position)
    {
        Transform node = new GameObject(name).transform;
        node.SetParent(parent, false);
        node.localPosition = position;
        return node;
    }

    private static Mesh GetBuiltinMesh(PrimitiveType type)
    {
        if (type == PrimitiveType.Cube && cubeMesh != null) return cubeMesh;
        if (type == PrimitiveType.Cylinder && cylinderMesh != null) return cylinderMesh;
        if (type == PrimitiveType.Quad && quadMesh != null) return quadMesh;

        var temp = GameObject.CreatePrimitive(type);
        var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        temp.SetActive(false);
        Destroy(temp);
        if (type == PrimitiveType.Cube) cubeMesh = mesh;
        else if (type == PrimitiveType.Cylinder) cylinderMesh = mesh;
        else if (type == PrimitiveType.Quad) quadMesh = mesh;
        return mesh;
    }

    private static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position,
        Vector3 scale, Material material, bool collidable)
    {
        if (collidable)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            primitive.GetComponent<MeshRenderer>().sharedMaterial = material;
            return primitive;
        }

        var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        shape.transform.SetParent(parent, false);
        shape.transform.localPosition = position;
        shape.transform.localScale = scale;
        shape.GetComponent<MeshFilter>().sharedMesh = GetBuiltinMesh(type);
        shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        return shape;
    }

    private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collidable = false) =>
        Shape(PrimitiveType.Cube, name, parent, position, scale, material, collidable);

    private static GameObject Cylinder(string name, Transform parent, Vector3 position, Vector3 scale, Material material) =>
        Shape(PrimitiveType.Cylinder, name, parent, position, scale, material, false);

    private void Sign(Transform parent, Vector3 position, string text, bool addBacking = true)
    {
        if (addBacking)
            Box("Papan Petunjuk", parent, position + Vector3.forward * 0.065f, new Vector3(2.65f, 0.48f, 0.10f), steel);
        var label = Node("Petunjuk", parent, position).gameObject.AddComponent<TextMeshPro>();
        label.font = hudFont;
        label.text = text;
        label.fontSize = 2.0f;
        label.color = new Color(0.81f, 0.98f, 0.96f);
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(3f, 0.48f);
    }

    private static Light Point(string name, Transform parent, Vector3 position, Color color, float intensity, float range)
    {
        var light = Node(name, parent, position).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private T Own<T>(T asset) where T : Object
    {
        generatedAssets.Add(asset);
        return asset;
    }
}
