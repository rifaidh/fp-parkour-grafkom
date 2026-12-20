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

    [SerializeField] private ParkourLayout[] sceneLayouts = System.Array.Empty<ParkourLayout>();

    public ParkourLayout GetSceneLayout(int level)
    {
        return level >= 1 && level <= sceneLayouts.Length ? sceneLayouts[level - 1] : null;
    }

    private const float RoofHeight = 0.5f;
    private const float FallHeight = -20f;
    // Dinding pembatas: menutup sisi kiri/kanan atap agar obstacle tidak bisa dihindari lewat pinggir.
    private const float RoofEdge = 5.9f;        // tepi atap = 6.0
    private const float SideWallHeight = 2.4f;  // lebih tinggi dari lompatan maksimum (≈1.54 m)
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
        ParkourLayout layout = GetSceneLayout(currentLevel);
        foreach (var entry in sceneLayouts)
            if (entry != null) entry.gameObject.SetActive(entry == layout);

        var prefab = layout == null ? Resources.Load<GameObject>($"ParkourLayouts/Level{currentLevel:00}") : null;
        if (layout == null && prefab == null)
        {
            layout = BuildEnvironment(currentLevel);
        }
        else
        {
            foreach (var roof in rooftops)
                if (roof != null) roof.gameObject.SetActive(false);
            GetCoinTemplateAndHideOriginals();
            if (layout == null)
            {
                var level = Instantiate(prefab, transform);
                level.name = $"Level {currentLevel:00} - {activeTheme.Title}";
                layout = level.GetComponent<ParkourLayout>();
            }

            sparkMaterial = layout.portalAura.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            portalEnergyMaterial = Own(new Material(layout.portalEnergy));
            foreach (var renderer in layout.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.sharedMaterial == layout.portalEnergy)
                    renderer.sharedMaterial = portalEnergyMaterial;
        }

        SetupLighting(activeTheme);
        if (layout.skylinePrefab != null)
        {
            var skyline = Instantiate(layout.skylinePrefab, transform);
            skyline.name = layout.skylinePrefab.name;
        }

        var clouds = layout.cloudPrefab != null ? Instantiate(layout.cloudPrefab, transform) : layout.clouds;
        if (clouds != null) clouds.name = "Lautan Awan";
        StartClouds(clouds);
        radarLayer = LayerMask.NameToLayer("Minimap");
        Transform start = layout.spawn;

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

        // Adopt existing scene Main Camera so Display 1 renders seamlessly in both Edit Mode and Play Mode!
        Camera camera = Camera.main;
        if (camera == null)
        {
            camera = Node("Main Camera", player.transform, new Vector3(0, 1.61f, 0)).gameObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
        }
        else
        {
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.61f, 0f);
            camera.transform.localRotation = Quaternion.identity;
            if (camera.GetComponent<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();
        }
        camera.nearClipPlane = 0.04f;
        camera.farClipPlane = 240f;
        camera.fieldOfView = 72f;
        camera.cullingMask &= ~(1 << radarLayer);

        var movement = player.AddComponent<PlayerController>();
        BuildPlayerAvatar(player.transform, movement);
        var score = player.AddComponent<PlayerScore>();
        score.Initialize(layout.coins.Length);
        var run = player.AddComponent<ParkourRun>();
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

    private ParkourLayout BuildEnvironment(int currentLevel)
    {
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

        var clouds = BuildClouds();
        BuildCity(currentLevel);
        BuildAmbientDrones();

        Animator gate;
        ParticleSystem aura;
        Light portalLight;
        Transform start;

        if (currentLevel == 1)
        {
            activeRooftops = rooftops;
            // Tight, fair gaps rewarding walk/sprint + jump combos!
            activeRooftops[0].position = new Vector3(0f, 0f, 0f);
            activeRooftops[1].position = new Vector3(0f, 0f, 15.2f);
            activeRooftops[2].position = new Vector3(0f, 0f, 35.8f);
            activeRooftops[3].position = new Vector3(0f, 4.4f, 50.8f);

            string[] names = { "RUN", "OBSTACLE", "BOUNCE", "PORTAL" };
            for (int index = 0; index < activeRooftops.Length; index++)
                DecorateRoof(activeRooftops[index], index, names[index]);

            // Clean open runway at Rooftop 01 -> sprint+jump arc across gap!
            GameObject coinTemplate = GetCoinTemplateAndHideOriginals();
            var l1Coins = new List<GameObject>();
            SpawnCoinLine(coinTemplate, l1Coins, activeRooftops[0], new Vector3(0f, RoofHeight + 1.15f, -2.5f), new Vector3(0f, RoofHeight + 1.15f, 3.2f), 4);
            SpawnCoinArc(coinTemplate, l1Coins, activeRooftops[0], new Vector3(0f, RoofHeight + 1.1f, 5.8f), new Vector3(0f, RoofHeight + 1.1f, 9.4f), 1.45f, 3);
            SpawnCoinLine(coinTemplate, l1Coins, activeRooftops[1], new Vector3(0f, RoofHeight + 1.15f, -4.0f), new Vector3(0f, RoofHeight + 1.15f, 2.2f), 4);
            SpawnCoinLine(coinTemplate, l1Coins, activeRooftops[2], new Vector3(0f, RoofHeight + 1.05f, -3.5f), new Vector3(0f, RoofHeight + 1.05f, 2.2f), 3);
            SpawnCoinArc(coinTemplate, l1Coins, activeRooftops[2], new Vector3(0f, RoofHeight + 2.2f, 5.6f), new Vector3(0f, 4.4f + RoofHeight + 1.2f, 9.6f), 2.3f, 3);
            SpawnCoinLine(coinTemplate, l1Coins, activeRooftops[3], new Vector3(0f, RoofHeight + 1.15f, -3.2f), new Vector3(0f, RoofHeight + 1.15f, 0.2f), 3);

            // Clean open runway at Rooftop 01 -> balance beam & jump kicker variety (NO water tower!)
            BuildBalanceBeam(activeRooftops[0], 0.8f, 4.6f);
            BuildJumpKicker(activeRooftops[0], -3.6f, 1.5f);
            activeCoins = l1Coins.ToArray();
            BuildCoins(activeCoins);

            // Satu obstacle per atap & satu cara menyeberang per celah (Moving Platform).
            BuildSweeper(activeRooftops[1], activeTheme.SweeperSpeed);
            BuildPlatform(activeRooftops[1], activeRooftops[2], activeTheme.PlatformSpeed, activeTheme.PlatformWait);
            BuildPistonBumper(activeRooftops[2], -3.1f, 2.2f, 0f);
            BuildBouncePad(activeRooftops[2]);
            BuildCheckpoints(activeRooftops, 2);
            gate = BuildPortal(activeRooftops[3], out aura, out portalLight);
            start = Node("Titik Mulai", activeRooftops[0], new Vector3(0f, RoofHeight + 0.08f, -4.6f));
        }
        else
        {
            BuildProceduralLevel(currentLevel, activeTheme, out gate, out aura, out portalLight, out start);
        }

        BuildBirdFlocks();

        MakeTrigger("Fall Kill Zone", transform, new Vector3(0f, FallHeight - 1f, 45f),
            new Vector3(360f, 2f, 420f), ParkourTrigger.Action.Fall);
        var layout = gameObject.AddComponent<ParkourLayout>();
        layout.spawn = start;
        layout.gate = gate;
        layout.portalAura = aura;
        layout.portalLight = portalLight;
        layout.clouds = clouds;
        layout.portalEnergy = portalEnergyMaterial;
        layout.coins = activeCoins;
        return layout;
    }

#if UNITY_EDITOR
    public ParkourLayout BakeEnvironment(int level, System.Action<Object> saveAsset)
    {
        var authoredRoofs = rooftops;
        var authoredCoins = coins;
        rooftops = new Transform[authoredRoofs.Length];
        for (int i = 0; i < authoredRoofs.Length; i++)
            rooftops[i] = Instantiate(authoredRoofs[i], authoredRoofs[i].position, authoredRoofs[i].rotation, transform);
        coins = new GameObject[authoredCoins.Length];
        for (int i = 0; i < authoredCoins.Length; i++)
            if (authoredCoins[i] != null)
                coins[i] = Instantiate(authoredCoins[i], authoredCoins[i].transform.position, authoredCoins[i].transform.rotation, transform);

        var layout = BuildEnvironment(level);
        foreach (var coin in coins)
            if (coin != null) DestroyImmediate(coin);
        if (level != 1)
            foreach (var roof in rooftops)
                if (roof != null) DestroyImmediate(roof.gameObject);

        foreach (var asset in generatedAssets)
            if (asset != null) saveAsset(asset);
        generatedAssets.Clear();
        return layout;
    }
#endif

    private void BuildPlayerAvatar(Transform player, PlayerController movement)
    {
        // Lara Croft-inspired athletic explorer heroine materials (zero-GC, owned & cleaned on destroy)
        Material skinMat = Surface("Skin", new Color(0.87f, 0.67f, 0.54f), 0.02f, 0.30f);
        Material tankMat = Surface("TankTop", new Color(0.14f, 0.42f, 0.42f), 0.05f, 0.25f);
        Material denimMat = Surface("HotPantsDenim", new Color(0.16f, 0.31f, 0.52f), 0.06f, 0.20f);
        Material leatherMat = Surface("LeatherGear", new Color(0.30f, 0.18f, 0.10f), 0.10f, 0.35f);
        Material hairMat = Surface("HairBrown", new Color(0.20f, 0.11f, 0.06f), 0.08f, 0.45f);
        Material bootMat = Surface("BootsDark", new Color(0.12f, 0.09f, 0.08f), 0.12f, 0.38f);
        Material brassMat = Surface("BrassBuckle", new Color(0.82f, 0.66f, 0.28f), 0.72f, 0.65f);
        Material sockMat = Surface("SocksCream", new Color(0.88f, 0.85f, 0.78f), 0.02f, 0.20f);
        Material eyeMat = Surface("Shades", new Color(0.08f, 0.10f, 0.14f), 0.65f, 0.88f);

        var root = Node("Avatar Runner", player, Vector3.zero);
        var hips = Node("Hips", root, new Vector3(0f, 0.86f, 0f));

        // Denim hot pants pelvis + leather utility belt + brass buckle
        Box("Celana Denim", hips, Vector3.zero, new Vector3(0.31f, 0.17f, 0.21f), denimMat);
        Box("Sabuk", hips, new Vector3(0f, 0.075f, 0f), new Vector3(0.325f, 0.045f, 0.225f), leatherMat);
        Box("Gesper", hips, new Vector3(0f, 0.075f, 0.118f), new Vector3(0.075f, 0.055f, 0.025f), brassMat);
        Box("Kantong Sabuk", hips, new Vector3(0.165f, 0.03f, 0f), new Vector3(0.055f, 0.09f, 0.11f), leatherMat);

        // Articulated Torso: fitted waist midriff + teal athletic tank top + shoulder straps + leather explorer backpack
        var torso = Node("Torso", hips, new Vector3(0f, 0.09f, 0f));
        Box("Pinggang", torso, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.15f, 0.165f), tankMat);
        Box("Atasan Tanktop", torso, new Vector3(0f, 0.26f, 0.01f), new Vector3(0.30f, 0.28f, 0.205f), tankMat);
        Box("Bahu Atas", torso, new Vector3(0f, 0.42f, 0f), new Vector3(0.33f, 0.09f, 0.17f), skinMat);
        Box("Tali Tank Kiri", torso, new Vector3(-0.095f, 0.425f, 0.02f), new Vector3(0.035f, 0.11f, 0.18f), tankMat);
        Box("Tali Tank Kanan", torso, new Vector3(0.095f, 0.425f, 0.02f), new Vector3(0.035f, 0.11f, 0.18f), tankMat);

        // Explorer leather backpack with straps, brass clasps & bedroll
        Box("Tas Punggung", torso, new Vector3(0f, 0.26f, -0.155f), new Vector3(0.24f, 0.29f, 0.13f), leatherMat);
        Box("Tutup Tas", torso, new Vector3(0f, 0.36f, -0.165f), new Vector3(0.255f, 0.09f, 0.138f), leatherMat);
        Box("Kancing Tas Kiri", torso, new Vector3(-0.07f, 0.31f, -0.225f), new Vector3(0.03f, 0.055f, 0.02f), brassMat);
        Box("Kancing Tas Kanan", torso, new Vector3(0.07f, 0.31f, -0.225f), new Vector3(0.03f, 0.055f, 0.02f), brassMat);
        Box("Gulungan Tas", torso, new Vector3(0f, 0.43f, -0.155f), new Vector3(0.26f, 0.085f, 0.09f), sockMat);
        Box("Tali Ransel Kiri", torso, new Vector3(-0.11f, 0.29f, 0.01f), new Vector3(0.032f, 0.34f, 0.23f), leatherMat);
        Box("Tali Ransel Kanan", torso, new Vector3(0.11f, 0.29f, 0.01f), new Vector3(0.032f, 0.34f, 0.23f), leatherMat);

        // Head, hair crown, sunglasses & articulated swinging ponytail (kunciran!)
        var head = Node("Head", torso, new Vector3(0f, 0.50f, 0f));
        Box("Leher", head, new Vector3(0f, 0.03f, 0f), new Vector3(0.095f, 0.09f, 0.095f), skinMat);
        Box("Wajah", head, new Vector3(0f, 0.17f, 0.005f), new Vector3(0.205f, 0.225f, 0.205f), skinMat);
        Box("Kacamata", head, new Vector3(0f, 0.185f, 0.108f), new Vector3(0.175f, 0.055f, 0.022f), eyeMat);
        Box("Rambut Atas", head, new Vector3(0f, 0.255f, -0.005f), new Vector3(0.228f, 0.095f, 0.23f), hairMat);
        Box("Rambut Belakang", head, new Vector3(0f, 0.17f, -0.08f), new Vector3(0.225f, 0.19f, 0.085f), hairMat);
        Box("Poni Kiri", head, new Vector3(-0.085f, 0.20f, 0.075f), new Vector3(0.055f, 0.11f, 0.07f), hairMat);
        Box("Poni Kanan", head, new Vector3(0.085f, 0.20f, 0.075f), new Vector3(0.055f, 0.11f, 0.07f), hairMat);

        // Articulated 2-segment ponytail (kunciran) with hairband
        var ponytail = Node("Ponytail", head, new Vector3(0f, 0.21f, -0.12f));
        Box("Ikat Rambut", ponytail, Vector3.zero, new Vector3(0.085f, 0.065f, 0.065f), tankMat);
        Box("Kuncir Atas", ponytail, new Vector3(0f, -0.095f, -0.045f), new Vector3(0.078f, 0.21f, 0.085f), hairMat);
        var ponytailTip = Node("PonytailTip", ponytail, new Vector3(0f, -0.19f, -0.065f));
        Box("Kuncir Bawah", ponytailTip, new Vector3(0f, -0.11f, -0.02f), new Vector3(0.058f, 0.23f, 0.062f), hairMat);

        // Articulated Left Arm (bare skin + leather fingerless glove cuff)
        var lUpperArm = Node("LeftUpperArm", torso, new Vector3(-0.20f, 0.41f, 0f));
        Box("Lengan Atas Kiri", lUpperArm, new Vector3(0f, -0.125f, 0f), new Vector3(0.085f, 0.26f, 0.088f), skinMat);
        var lForeArm = Node("LeftForeArm", lUpperArm, new Vector3(0f, -0.255f, 0f));
        Box("Lengan Bawah Kiri", lForeArm, new Vector3(0f, -0.105f, 0f), new Vector3(0.075f, 0.22f, 0.078f), skinMat);
        Box("Sarung Tangan Kiri", lForeArm, new Vector3(0f, -0.215f, 0f), new Vector3(0.080f, 0.085f, 0.082f), leatherMat);

        // Articulated Right Arm
        var rUpperArm = Node("RightUpperArm", torso, new Vector3(0.20f, 0.41f, 0f));
        Box("Lengan Atas Kanan", rUpperArm, new Vector3(0f, -0.125f, 0f), new Vector3(0.085f, 0.26f, 0.088f), skinMat);
        var rForeArm = Node("RightForeArm", rUpperArm, new Vector3(0f, -0.255f, 0f));
        Box("Lengan Bawah Kanan", rForeArm, new Vector3(0f, -0.105f, 0f), new Vector3(0.075f, 0.22f, 0.078f), skinMat);
        Box("Sarung Tangan Kanan", rForeArm, new Vector3(0f, -0.215f, 0f), new Vector3(0.080f, 0.085f, 0.082f), leatherMat);

        // Articulated Left Leg (denim short cuff + bare thigh + leather thigh strap + knee + calf + sock + hiking boot)
        var lThigh = Node("LeftThigh", hips, new Vector3(-0.095f, -0.06f, 0f));
        Box("Ujung HotPants Kiri", lThigh, new Vector3(0f, -0.065f, 0f), new Vector3(0.145f, 0.14f, 0.155f), denimMat);
        Box("Paha Kiri", lThigh, new Vector3(0f, -0.25f, 0f), new Vector3(0.118f, 0.26f, 0.125f), skinMat);
        Box("Strap Paha Kiri", lThigh, new Vector3(0f, -0.22f, 0f), new Vector3(0.130f, 0.04f, 0.136f), leatherMat);
        var lShin = Node("LeftShin", lThigh, new Vector3(0f, -0.385f, 0f));
        Box("Betis Kiri", lShin, new Vector3(0f, -0.16f, 0f), new Vector3(0.096f, 0.31f, 0.105f), skinMat);
        Box("Kaos Kaki Kiri", lShin, new Vector3(0f, -0.305f, 0f), new Vector3(0.104f, 0.08f, 0.112f), sockMat);
        Box("Sepatu Boot Kiri", lShin, new Vector3(0f, -0.38f, 0.045f), new Vector3(0.118f, 0.095f, 0.22f), bootMat);

        // Articulated Right Leg
        var rThigh = Node("RightThigh", hips, new Vector3(0.095f, -0.06f, 0f));
        Box("Ujung HotPants Kanan", rThigh, new Vector3(0f, -0.065f, 0f), new Vector3(0.145f, 0.14f, 0.155f), denimMat);
        Box("Paha Kanan", rThigh, new Vector3(0f, -0.25f, 0f), new Vector3(0.118f, 0.26f, 0.125f), skinMat);
        Box("Strap Paha Kanan", rThigh, new Vector3(0f, -0.22f, 0f), new Vector3(0.130f, 0.04f, 0.136f), leatherMat);
        Box("Pouch Paha Kanan", rThigh, new Vector3(0.072f, -0.22f, 0f), new Vector3(0.036f, 0.10f, 0.075f), leatherMat);
        var rShin = Node("RightShin", rThigh, new Vector3(0f, -0.385f, 0f));
        Box("Betis Kanan", rShin, new Vector3(0f, -0.16f, 0f), new Vector3(0.096f, 0.31f, 0.105f), skinMat);
        Box("Kaos Kaki Kanan", rShin, new Vector3(0f, -0.305f, 0f), new Vector3(0.104f, 0.08f, 0.112f), sockMat);
        Box("Sepatu Boot Kanan", rShin, new Vector3(0f, -0.38f, 0.045f), new Vector3(0.118f, 0.095f, 0.22f), bootMat);

        movement.BindAvatar(new PlayerController.AvatarRig
        {
            Root = root,
            Hips = hips,
            Torso = torso,
            Head = head,
            Ponytail = ponytail,
            PonytailTip = ponytailTip,
            LeftUpperArm = lUpperArm,
            LeftForeArm = lForeArm,
            RightUpperArm = rUpperArm,
            RightForeArm = rForeArm,
            LeftThigh = lThigh,
            LeftShin = lShin,
            RightThigh = rThigh,
            RightShin = rShin
        });
    }

    private void BuildCity(int levelSeedOffset)
    {
        var city = Node("Skyline", transform, Vector3.zero);
        var random = new System.Random(841 + levelSeedOffset * 97);

        // Layer 1: Midground detailed city towers with penthouses, water towers, billboards & beacons
        for (int row = 0; row < 9; row++)
        for (int lane = -4; lane <= 4; lane++)
        {
            if (Mathf.Abs(lane) <= 1 && row >= 0 && row < 6) continue;
            float x = lane * 19.5f + (float)random.NextDouble() * 6.5f;
            float z = row * 18.5f - 22f + (float)random.NextDouble() * 7.5f;
            float height = -6f - (float)random.NextDouble() * 26f;
            var tower = Instantiate(buildingPrefab, city);
            tower.name = "Menara Skyline";
            tower.transform.localPosition = new Vector3(x, height, z);
            tower.transform.localRotation = Quaternion.Euler(0, lane * 2.8f, 0);
            float width = 0.68f + (float)random.NextDouble() * 0.56f;
            tower.transform.localScale = new Vector3(width, 0.78f + (float)random.NextDouble() * 0.28f, width);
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
                    Box("Antena", tower.transform, new Vector3(1.5f, 4.2f, -1f), new Vector3(0.28f, 6.8f, 0.28f), steel);
                    var lamp = Point("Beacon Antena", tower.transform, new Vector3(1.5f, 7.8f, -1f), activeTheme.AccentPrimary, 2.2f, 10f);
                    ambientMotion.RegisterBeacon(lamp, 2.2f, 1.8f + (float)random.NextDouble() * 1.2f, (float)random.NextDouble() * 6.28f);
                }
            }
            else if (Mathf.Abs(lane) == 2 && row < 6)
            {
                // Urban architectural billboard facing inward slightly (away from gameplay path)
                float faceX = lane > 0 ? -3.4f : 3.4f;
                Box("Papan Reklame", tower.transform, new Vector3(faceX, -1.8f, 0f), new Vector3(0.35f, 3.2f, 6.2f), steel);
                Box("Aksen Reklame", tower.transform, new Vector3(faceX + (lane > 0 ? -0.2f : 0.2f), -1.8f, 0f),
                    new Vector3(0.08f, 2.4f, 5.4f), (row % 3 == 0) ? amber : mint);
            }
            else if (row % 3 == 1)
            {
                // Rooftop water tank silhouette for grounded urban realism
                Cylinder("Menara Air", tower.transform, new Vector3(2.2f, 2.0f, 1.8f), new Vector3(2.1f, 2.0f, 2.1f), trim);
            }
        }

        // Layer 2: Distant parallax horizon megastructures fading softly into atmospheric fog
        var horizon = Node("Horizon Megastructures", transform, Vector3.zero);
        for (int i = 0; i < 18; i++)
        {
            float angle = (i / 18f) * Mathf.PI * 2f;
            float dist = 105f + (float)random.NextDouble() * 32f;
            float hx = Mathf.Cos(angle) * dist;
            float hz = 38f + Mathf.Sin(angle) * dist;
            float hw = 14f + (float)random.NextDouble() * 14f;
            float hh = 55f + (float)random.NextDouble() * 65f;
            Box("Gedung Jauh", horizon, new Vector3(hx, -20f + hh * 0.5f, hz), new Vector3(hw, hh, hw),
                skylineWindowMaterial != null ? skylineWindowMaterial : steel, false);
        }
    }

    private void BuildAmbientDrones()
    {
        var group = Node("Drones", transform, Vector3.zero);
        for (int i = 0; i < 4; i++)
        {
            var drone = Node($"Sky Drone {i + 1}", group, Vector3.zero);
            Box("Rangka Drone", drone, Vector3.zero, new Vector3(0.75f, 0.16f, 1.15f), steel);
            Box("Lampu Depan", drone, new Vector3(0f, 0f, 0.60f), new Vector3(0.45f, 0.08f, 0.06f), mint);
            Box("Lampu Belakang", drone, new Vector3(0f, 0f, -0.60f), new Vector3(0.35f, 0.08f, 0.06f), amber);
            float altitude = 11f + i * 4.8f;
            float rx = 20f + i * 9f;
            float rz = 26f + i * 10f;
            ambientMotion.RegisterDrone(drone, new Vector3((i - 1.5f) * 7f, altitude, 28f + i * 12f), rx, rz, 0.13f + i * 0.035f, i * 1.6f, 0.9f);
        }
    }

    private void BuildBirdFlocks()
    {
        var flockGroup = Node("Burung Kota", transform, Vector3.zero);
        for (int f = 0; f < 2; f++)
        {
            Vector3 center = new Vector3(f == 0 ? -16f : 18f, 14f + f * 5f, 22f + f * 28f);
            for (int b = 0; b < 4; b++)
            {
                var bird = Node($"Burung {f + 1}-{b + 1}", flockGroup, center);
                Box("Badan Burung", bird, Vector3.zero, new Vector3(0.14f, 0.10f, 0.34f), steel);
                var lWing = Node("Sayap Kiri", bird, new Vector3(-0.06f, 0.02f, 0f));
                Box("Bulu Kiri", lWing, new Vector3(-0.24f, 0f, 0f), new Vector3(0.48f, 0.04f, 0.18f), steel);
                var rWing = Node("Sayap Kanan", bird, new Vector3(0.06f, 0.02f, 0f));
                Box("Bulu Kanan", rWing, new Vector3(0.24f, 0f, 0f), new Vector3(0.48f, 0.04f, 0.18f), steel);
                ambientMotion.RegisterBird(bird, lWing, rWing, center + new Vector3((b - 1.5f) * 1.8f, b * 0.4f, b * 1.2f),
                    16f + b * 2.5f, 20f + b * 3f, 0.22f + f * 0.05f, b * 0.42f + f * 3.1f, 6.8f + b * 0.6f, 0.7f);
            }
        }
    }

    private GameObject GetCoinTemplateAndHideOriginals()
    {
        GameObject template = null;
        if (coins != null)
        {
            foreach (var c in coins)
            {
                if (c != null)
                {
                    if (template == null) template = c;
                    c.SetActive(false);
                }
            }
        }
        return template;
    }

    private void SpawnCoinLine(GameObject template, List<GameObject> list, Transform parent, Vector3 localStart, Vector3 localEnd, int count)
    {
        if (template == null || count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : (float)i / (count - 1);
            var c = Instantiate(template, parent);
            c.name = $"Coin {list.Count + 1:00}";
            c.transform.localPosition = Vector3.Lerp(localStart, localEnd, t);
            c.SetActive(true);
            list.Add(c);
        }
    }

    private void SpawnCoinArc(GameObject template, List<GameObject> list, Transform parent, Vector3 localStart, Vector3 localEnd, float arcHeight, int count)
    {
        if (template == null || count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : (float)i / (count - 1);
            Vector3 p = Vector3.Lerp(localStart, localEnd, t);
            p.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
            var c = Instantiate(template, parent);
            c.name = $"Coin {list.Count + 1:00}";
            c.transform.localPosition = p;
            c.SetActive(true);
            list.Add(c);
        }
    }

    private void BuildProceduralLevel(int level, ParkourLevelTheme theme,
        out Animator gate, out ParticleSystem aura, out Light portalLight, out Transform start)
    {
        // Hide Level 1 scene rooftops & coins without destroying them
        foreach (var r in rooftops)
            if (r != null) r.gameObject.SetActive(false);
        GameObject coinTemplate = GetCoinTemplateAndHideOriginals();

        var levelRoot = Node($"Level {level:00} - {theme.Title}", transform, Vector3.zero);

        Vector3[] positions;
        string[] labels;
        int[] hurdleIndices;
        int[] sweeperIndices;
        int[] slideIndices;
        int[] pistonIndices;
        int[] pendulumIndices;
        int[] bounceIndices;
        int[] platformPairs; // pairs: fromIdx, toIdx
        int[] checkpointIndices;

        // Every level starts with an open runway (no slide gantry shoved in front of spawn!)
        // Gaps tuned for walk/sprint + jump combos (flat sprint jump ≈ 6.15m).
        // Aturan: SATU obstacle per atap & SATU cara menyeberang per celah (Moving Platform).
        switch (level)
        {
            case 2: // Easy-Medium
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(0f, 0.4f, 15.2f),
                    new Vector3(0f, 0.4f, 36.2f),
                    new Vector3(0f, 4.6f, 51.2f),
                    new Vector3(0f, 4.9f, 66.5f)
                };
                labels = new[] { "RUN", "HURDLE", "PALANG", "LUNCUR", "PORTAL" };
                hurdleIndices = new[] { 1 };
                sweeperIndices = new[] { 2 };
                slideIndices = new[] { 3 };
                pistonIndices = System.Array.Empty<int>();
                pendulumIndices = System.Array.Empty<int>();
                bounceIndices = new[] { 2 };
                platformPairs = new[] { 1, 2 };
                checkpointIndices = new[] { 2, 3 };
                break;

            case 3: // Medium
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(-7.5f, 0.4f, 18.5f),
                    new Vector3(-7.5f, 4.6f, 33.5f),
                    new Vector3(0f, 5.0f, 52.0f),
                    new Vector3(0f, 9.2f, 67.0f)
                };
                labels = new[] { "RUN", "PALANG", "AYUNAN", "PISTON", "PORTAL" };
                hurdleIndices = System.Array.Empty<int>();
                sweeperIndices = new[] { 1 };
                slideIndices = System.Array.Empty<int>();
                pistonIndices = new[] { 3 };
                pendulumIndices = new[] { 2 };
                bounceIndices = new[] { 1, 3 };
                platformPairs = new[] { 0, 1, 2, 3 };
                checkpointIndices = new[] { 1, 3 };
                break;

            case 4: // Hard
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(0f, 0.4f, 15.4f),
                    new Vector3(8.5f, 0.6f, 34.5f),
                    new Vector3(8.5f, 4.8f, 49.8f),
                    new Vector3(0f, 5.2f, 69.0f),
                    new Vector3(0f, 9.5f, 84.2f)
                };
                labels = new[] { "RUN", "PALANG", "COMBO", "ORBIT", "PUNCAK", "PORTAL" };
                hurdleIndices = System.Array.Empty<int>();
                sweeperIndices = new[] { 1 };
                slideIndices = new[] { 4 };
                pistonIndices = new[] { 3 };
                pendulumIndices = new[] { 2 };
                bounceIndices = new[] { 2, 4 };
                platformPairs = new[] { 1, 2, 3, 4 };
                checkpointIndices = new[] { 2, 4 };
                break;

            default: // Level 5 — Master Finale
                positions = new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(-8.5f, 0.5f, 19.0f),
                    new Vector3(-8.5f, 4.8f, 34.2f),
                    new Vector3(8.5f, 5.2f, 54.5f),
                    new Vector3(8.5f, 5.6f, 69.8f),
                    new Vector3(8.5f, 10.0f, 85.0f)
                };
                labels = new[] { "RUN", "GAUNTLET", "PALANG", "SPRINT", "FINALE", "PORTAL" };
                hurdleIndices = System.Array.Empty<int>();
                sweeperIndices = new[] { 4 };
                slideIndices = new[] { 1 };
                pistonIndices = new[] { 3 };
                pendulumIndices = new[] { 2 };
                bounceIndices = new[] { 1, 4 };
                platformPairs = new[] { 0, 1, 2, 3 };
                checkpointIndices = new[] { 1, 3 };
                break;
        }

        activeRooftops = new Transform[positions.Length];
        var coinList = new List<GameObject>();

        for (int i = 0; i < positions.Length; i++)
        {
            var roof = CreateProceduralRoof($"Rooftop {i + 1:00}", levelRoot, positions[i]);
            activeRooftops[i] = roof;
            DecorateRoof(roof, i, labels[i]);

            bool isLast = (i == positions.Length - 1);
            bool hasSlide = System.Array.IndexOf(slideIndices, i) >= 0;
            bool hasHurdle = System.Array.IndexOf(hurdleIndices, i) >= 0;
            bool hasBounce = System.Array.IndexOf(bounceIndices, i) >= 0;

            // Rich, readable coin trails guiding the player naturally through every obstacle!
            if (isLast)
            {
                SpawnCoinLine(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 1.15f, -3.5f), new Vector3(0f, RoofHeight + 1.15f, 0.2f), 4);
            }
            else if (hasSlide && hasHurdle)
            {
                SpawnCoinArc(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 1.1f, -3.4f), new Vector3(0f, RoofHeight + 1.1f, -1.0f), 0.9f, 3);
                SpawnCoinLine(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 0.55f, 0.6f), new Vector3(0f, RoofHeight + 0.55f, 2.8f), 3);
            }
            else if (hasSlide)
            {
                SpawnCoinLine(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 0.55f, -1.4f), new Vector3(0f, RoofHeight + 0.55f, 2.6f), 4);
            }
            else
            {
                SpawnCoinLine(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 1.15f, -3.2f), new Vector3(0f, RoofHeight + 1.15f, 2.2f), 4);
            }

            if (hasBounce && i + 1 < positions.Length)
            {
                float dy = positions[i + 1].y - positions[i].y;
                float dz = positions[i + 1].z - positions[i].z;
                SpawnCoinArc(coinTemplate, coinList, roof, new Vector3(0f, RoofHeight + 2.2f, 5.6f),
                    new Vector3(0f, dy + RoofHeight + 1.2f, dz - 5.6f), 2.3f, 3);
            }
        }

        foreach (int idx in hurdleIndices)
            if (idx < activeRooftops.Length)
                BuildHurdle(activeRooftops[idx], -2.6f);

        float slideZ = level == 2 ? 0.8f : 1.55f;
        foreach (int idx in slideIndices)
            if (idx < activeRooftops.Length)
                BuildSlideBarrier(activeRooftops[idx], slideZ, level == 2 ? 4.4f : 0.42f); // level 2: terowongan slide

        foreach (int idx in sweeperIndices)
            if (idx < activeRooftops.Length)
                BuildSweeper(activeRooftops[idx], (level == 3 ? -1f : 1f) * (theme.SweeperSpeed + idx * 4f));

        for (int p = 0; p + 1 < platformPairs.Length; p += 2)
            BuildPlatform(activeRooftops[platformPairs[p]], activeRooftops[platformPairs[p + 1]], theme.PlatformSpeed, theme.PlatformWait);

        foreach (int idx in bounceIndices)
            if (idx < activeRooftops.Length)
                BuildBouncePad(activeRooftops[idx]);

        // Atap start: balok keseimbangan + kicker (tanpa penghalang).
        BuildBalanceBeam(activeRooftops[0], 0.9f, 4.4f);
        BuildJumpKicker(activeRooftops[0], (level % 2 == 0) ? -3.6f : 3.6f, 1.4f);

        // Batu loncatan hanya untuk celah yang tidak punya Moving Platform.
        bool gapHasPlatform = false;
        for (int p = 0; p + 1 < platformPairs.Length; p += 2)
            if (platformPairs[p] == 0 && platformPairs[p + 1] == 1)
                gapHasPlatform = true;
        if (!gapHasPlatform)
            BuildSteppingPylons(activeRooftops[0], activeRooftops[1]);

        foreach (int idx in pendulumIndices)
            if (idx < activeRooftops.Length)
                BuildSwingingPendulum(activeRooftops[idx], -0.4f, 1.85f + level * 0.2f, level * 0.7f);

        foreach (int idx in pistonIndices)
            if (idx < activeRooftops.Length)
                BuildPistonBumper(activeRooftops[idx], -3.0f, 2.4f + level * 0.2f, 1.6f);

        // Balok keseimbangan di atap sebelum portal (atap ini tidak punya obstacle).
        if (activeRooftops.Length == 5)
            BuildBalanceBeam(activeRooftops[4], -1.6f, 4.0f);

        // Rebuild coin count list after bonus tower coins are spawned
        activeCoins = coinList.ToArray();
        BuildCoins(activeCoins);

        BuildCheckpoints(activeRooftops, checkpointIndices);

        gate = BuildPortal(activeRooftops[activeRooftops.Length - 1], out aura, out portalLight);
        start = Node("Titik Mulai", activeRooftops[0], new Vector3(0f, RoofHeight + 0.08f, -4.5f));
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
        DecorateRoofDeck(details, index);
        // Saat bake di Editor, mesh hasil static batching tidak ikut tersimpan (objek jadi tak terlihat), jadi hanya dilakukan saat Play.
        if (Application.isPlaying)
            StaticBatchingUtility.Combine(details.gameObject);
    }

    // Dekorasi dek atap agar terlihat seperti atap gedung sungguhan; semua pada slot yang bebas dari obstacle.
    private void DecorateRoofDeck(Transform details, int index)
    {
        const float Y = RoofHeight;
        float flip = (index % 2 == 1) ? -1f : 1f;
        var decor = Node("Dekorasi Atap", details, Vector3.zero);

        // Sambungan membran & tambalan (datar, tidak menghalangi lari)
        foreach (float z in new[] { -4.2f, -1.4f, 1.4f, 4.2f })
            Box("Sambungan Membran", decor, new Vector3(0f, Y + 0.006f, z), new Vector3(11.6f, 0.012f, 0.05f), steel);
        foreach (float x in new[] { -2f, 2f })
            Box("Sambungan Membran", decor, new Vector3(x, Y + 0.006f, 0f), new Vector3(0.05f, 0.012f, 11.6f), steel);
        Box("Tambalan Atap", decor, new Vector3(-3.0f * flip, Y + 0.009f, -3.6f), new Vector3(2.2f, 0.012f, 1.6f), trim);
        Box("Tambalan Atap", decor, new Vector3(3.2f * flip, Y + 0.009f, 0.6f), new Vector3(1.8f, 0.012f, 2.4f), trim);
        Box("Tambalan Atap", decor, new Vector3(-2.6f * flip, Y + 0.009f, 3.4f), new Vector3(2.6f, 0.012f, 1.4f), trim);
        Cylinder("Noda Oli", decor, new Vector3(2.2f * flip, Y + 0.004f, -3.1f), new Vector3(1.3f, 0.003f, 0.9f), steel);
        Cylinder("Noda Oli", decor, new Vector3(-1.9f * flip, Y + 0.004f, 2.7f), new Vector3(0.9f, 0.003f, 0.7f), steel);

        // Garis aman putus-putus di pinggir
        for (int side = -1; side <= 1; side += 2)
            foreach (float z in new[] { -4.5f, -1.5f, 1.5f, 4.5f })
                Box("Garis Tepi", decor, new Vector3(side * 5.3f, Y + 0.012f, z), new Vector3(0.1f, 0.012f, 1.2f), amber);

        // Pintu akses atap
        Box("Bingkai Pintu Atap", decor, new Vector3(-2.9f * flip, Y + 0.02f, 2.9f), new Vector3(1.25f, 0.04f, 1.25f), steel);
        Box("Pintu Atap", decor, new Vector3(-2.9f * flip, Y + 0.05f, 2.9f), new Vector3(1.05f, 0.04f, 1.05f), trim);

        // Pipa di sepanjang pagar (tanpa collider)
        for (int side = -1; side <= 1; side += 2)
        {
            for (int run = 0; run < 2; run++)
            {
                float z0 = run == 0 ? -5.4f : 2.4f;
                float z1 = run == 0 ? -3.7f : 5.4f;
                var pipe = Cylinder("Pipa Atap", decor, new Vector3(side * 5.42f, Y + 0.14f, (z0 + z1) * 0.5f),
                    new Vector3(0.16f, (z1 - z0) * 0.5f, 0.16f), steel);
                pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Box("Klem Pipa", decor, new Vector3(side * 5.42f, Y + 0.1f, z0 + 0.25f), new Vector3(0.22f, 0.2f, 0.1f), steel);
                Box("Klem Pipa", decor, new Vector3(side * 5.42f, Y + 0.1f, z1 - 0.25f), new Vector3(0.22f, 0.2f, 0.1f), steel);
            }
        }

        // Properti 3D (collider). Posisi unit ventilasi sama dengan DecorateRoof agar tidak bertabrakan.
        float ventAX = index == 1 ? -4.65f : 4.2f, ventAZ = index == 0 ? -2.4f : 3.3f;
        float ventBX = index == 1 ? 4.65f : -4.4f, ventBZ = -1.8f;
        bool Blocked(float x, float z, float w, float d) =>
            (Mathf.Abs(x - ventAX) < (w + 1.4f) * 0.5f && Mathf.Abs(z - ventAZ) < (d + 2.0f) * 0.5f) ||
            (Mathf.Abs(x - ventBX) < (w + 1.4f) * 0.5f && Mathf.Abs(z - ventBZ) < (d + 2.0f) * 0.5f);

        if (index == 0)
        {
            // Rumah tangga (bulkhead) di sudut belakang-kiri atap start
            Box("Rumah Tangga", decor, new Vector3(-4.4f, Y + 1.3f, -4.6f), new Vector3(2.4f, 2.6f, 2.0f), trim, true);
            Box("Atap Rumah Tangga", decor, new Vector3(-4.4f, Y + 2.66f, -4.6f), new Vector3(2.6f, 0.12f, 2.2f), steel);
            Box("Pintu Rumah Tangga", decor, new Vector3(-4.4f, Y + 0.95f, -3.58f), new Vector3(0.9f, 1.9f, 0.05f), steel, true);
            Box("Strip Rumah Tangga", decor, new Vector3(-4.4f, Y + 2.3f, -3.58f), new Vector3(2.2f, 0.1f, 0.03f), amber);
        }
        else if (!Blocked(-4.6f, -5.0f, 0.9f, 0.55f))
        {
            Box("Panel Listrik", decor, new Vector3(-4.6f, Y + 0.65f, -5.0f), new Vector3(0.9f, 1.3f, 0.55f), trim, true);
            Box("Pintu Panel", decor, new Vector3(-4.6f, Y + 0.62f, -4.71f), new Vector3(0.72f, 1.1f, 0.03f), steel);
            Box("Strip Panel", decor, new Vector3(-4.6f, Y + 1.18f, -4.70f), new Vector3(0.72f, 0.08f, 0.03f), amber);
        }

        if (!Blocked(3.8f, -5.1f, 1.3f, 0.9f))
        {
            Box("Kondensor AC", decor, new Vector3(3.8f, Y + 0.45f, -5.1f), new Vector3(1.3f, 0.9f, 0.9f), trim, true);
            Cylinder("Kipas Kondensor", decor, new Vector3(3.8f, Y + 0.91f, -5.1f), new Vector3(0.8f, 0.02f, 0.8f), steel);
        }

        if (index != 0)
        {
            float skyX = !Blocked(-4.5f, 3.4f, 1.5f, 1.8f) ? -4.5f : (!Blocked(4.5f, 3.4f, 1.5f, 1.8f) ? 4.5f : 0f);
            if (skyX != 0f)
            {
                Box("Dudukan Skylight", decor, new Vector3(skyX, Y + 0.18f, 3.4f), new Vector3(1.5f, 0.36f, 1.8f), trim, true);
                Box("Kaca Skylight", decor, new Vector3(skyX, Y + 0.38f, 3.4f), new Vector3(1.3f, 0.04f, 1.6f), steel);
                Box("Strip Skylight", decor, new Vector3(skyX, Y + 0.405f, 3.4f), new Vector3(1.3f, 0.012f, 0.06f), mint);
            }
        }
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

    private void BuildBalanceBeam(Transform roof, float zLocal, float length)
    {
        // Elevated architectural steel balance beam with bolted support bases and teal centerline guide
        var beam = Node("Balok Keseimbangan", roof, new Vector3(0f, RoofHeight, zLocal));
        Box("Tumpuan A", beam, new Vector3(0f, 0.26f, -length * 0.42f), new Vector3(0.95f, 0.52f, 0.52f), trim, true);
        Box("Tumpuan B", beam, new Vector3(0f, 0.26f, length * 0.42f), new Vector3(0.95f, 0.52f, 0.52f), trim, true);
        Box("Plat Tumpuan A", beam, new Vector3(0f, 0.04f, -length * 0.42f), new Vector3(1.18f, 0.08f, 0.74f), steel, true);
        Box("Plat Tumpuan B", beam, new Vector3(0f, 0.04f, length * 0.42f), new Vector3(1.18f, 0.08f, 0.74f), steel, true);
        Box("Badan Balok", beam, new Vector3(0f, 0.58f, 0f), new Vector3(0.76f, 0.16f, length), steel, true);
        Box("Strip Tengah Balok", beam, new Vector3(0f, 0.675f, 0f), new Vector3(0.18f, 0.03f, length - 0.18f), mint);
        Box("List Sisi Kiri", beam, new Vector3(-0.37f, 0.62f, 0f), new Vector3(0.06f, 0.08f, length - 0.12f), amber);
        Box("List Sisi Kanan", beam, new Vector3(0.37f, 0.62f, 0f), new Vector3(0.06f, 0.08f, length - 0.12f), amber);
    }

    private void BuildPistonBumper(Transform roof, float zLocal, float speed, float phase)
    {
        // Dynamic lateral sliding bumper block riding a grounded recessed rail (knocks sideways, never resets!)
        var rail = Node("Rel Piston Geser", roof, new Vector3(0f, RoofHeight, zLocal));
        Box("Rangka Rel", rail, new Vector3(0f, 0.07f, 0f), new Vector3(7.4f, 0.14f, 0.76f), steel, true);
        Box("Strip Rel", rail, new Vector3(0f, 0.15f, 0f), new Vector3(7.1f, 0.025f, 0.12f), amber);
        // Dinding sisi (3.5 → tepi atap): blok piston menyapu seluruh koridor, tidak bisa dilewati dari pinggir.
        for (int side = -1; side <= 1; side += 2)
            Box("Stopper Rel", rail, new Vector3(side * 4.7f, SideWallHeight * 0.5f, 0f), new Vector3(2.4f, SideWallHeight, 0.88f), trim, true);

        var block = Node("Blok Piston", rail, new Vector3(0f, 0.92f, 0f));
        Box("Badan Piston", block, Vector3.zero, new Vector3(1.65f, 1.48f, 0.82f), steel);
        Box("Panel Depan Piston", block, new Vector3(0f, 0f, -0.43f), new Vector3(1.42f, 1.24f, 0.06f), amber);
        Box("Panel Belakang Piston", block, new Vector3(0f, 0f, 0.43f), new Vector3(1.42f, 1.24f, 0.06f), amber);
        Box("Topi Piston", block, new Vector3(0f, 0.76f, 0f), new Vector3(1.72f, 0.09f, 0.88f), trim);

        var hitCol = block.gameObject.AddComponent<BoxCollider>();
        hitCol.size = new Vector3(1.68f, 1.50f, 0.88f);
        hitCol.isTrigger = true;
        Kinematic(block.gameObject).interpolation = RigidbodyInterpolation.Interpolate;
        var trigger = block.gameObject.AddComponent<ParkourTrigger>();
        trigger.Effect = ParkourTrigger.Action.Hazard;
        trigger.KnockbackForce = 10.5f;

        ambientMotion.RegisterSlider(block, Vector3.right, 2.55f, speed, phase);
    }

    private void BuildSteppingPylons(Transform from, Transform to)
    {
        // Rhythmic Ninja Warrior stepping pads staggered on the left side across a rooftop gap
        Vector3 dir = to.position - from.position;
        dir.y = 0f;
        float gap = dir.magnitude - 12f;
        if (gap < 2.2f) return;

        Vector3 norm = dir.normalized;
        Vector3 side = new Vector3(-norm.z, 0f, norm.x);
        float baseY = Mathf.Max(from.position.y, to.position.y) + RoofHeight - 0.1f;
        int count = Mathf.Clamp(Mathf.FloorToInt(gap / 2.2f), 2, 3);
        var group = Node("Batu Loncatan", transform, Vector3.zero);

        for (int i = 0; i < count; i++)
        {
            float t = (i + 1f) / (count + 1f);
            float lateral = -2.4f + ((i % 2 == 0) ? -0.75f : 0.75f);
            Vector3 p = Vector3.Lerp(from.position + norm * 6f, to.position - norm * 6f, t) + side * lateral;
            p.y = baseY + Mathf.Sin(t * Mathf.PI) * 0.45f;

            var pad = Node($"Pijakan {i + 1}", group, p);
            Cylinder("Kolom Pijakan", pad, new Vector3(0f, -1.6f, 0f), new Vector3(0.55f, 1.6f, 0.55f), steel);
            Cylinder("Dek Pijakan", pad, Vector3.zero, new Vector3(1.85f, 0.14f, 1.85f), trim);
            Cylinder("Ring Pijakan", pad, new Vector3(0f, 0.15f, 0f), new Vector3(1.65f, 0.04f, 1.65f), (i % 2 == 0) ? mint : amber);

            var col = pad.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(1.85f, 0.30f, 1.85f);
            col.center = new Vector3(0f, 0.02f, 0f);
        }
    }

    private void BuildJumpKicker(Transform roof, float sideX, float zLocal)
    {
        // Angled steel side kicker ramp with glowing edge trim for stylish side-route jumps
        var ramp = Node("Ramp Kicker", roof, new Vector3(sideX, RoofHeight, zLocal));
        Box("Dasar Ramp", ramp, new Vector3(0f, 0.22f, 0f), new Vector3(1.8f, 0.44f, 2.2f), trim, true);
        var slope = Box("Papan Miring", ramp, new Vector3(0f, 0.52f, 0.25f), new Vector3(1.75f, 0.16f, 2.4f), steel, true);
        slope.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        var strip = Box("Strip Ramp", ramp, new Vector3(0f, 0.62f, 0.25f), new Vector3(1.45f, 0.04f, 2.2f), amber);
        strip.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
    }

    private void BuildHangBar(Transform from, Transform to)
    {
        // Overhead steel monkey-bar / zipline rack spanning beside the moving platform for Ninja Warrior traversal!
        Vector3 dir = to.position - from.position;
        dir.y = 0f;
        Vector3 norm = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        Vector3 side = new Vector3(-norm.z, 0f, norm.x);
        float maxComp = Mathf.Max(Mathf.Abs(norm.x), Mathf.Abs(norm.z));
        float edgeDist = 6.0f / Mathf.Max(0.1f, maxComp);

        // Anchor pillars slightly offset to the right side so it doesn't collide with the platform dock
        float railY = Mathf.Max(from.position.y, to.position.y) + RoofHeight + 2.65f;
        Vector3 startWorld = from.position + norm * (edgeDist - 0.8f) + side * 2.5f;
        startWorld.y = railY;
        Vector3 endWorld = to.position - norm * (edgeDist - 0.8f) + side * 2.5f;
        endWorld.y = railY;

        float spanLen = Vector3.Distance(startWorld, endWorld);
        Vector3 mid = (startWorld + endWorld) * 0.5f;
        Quaternion rot = Quaternion.LookRotation((endWorld - startWorld).normalized, Vector3.up);

        var rack = Node("Monkey Bar Hang", transform, mid);
        rack.rotation = rot;

        // Main steel overhead rail bar
        Box("Rel Gantung", rack, Vector3.zero, new Vector3(0.18f, 0.16f, spanLen), steel, false);
        Box("Strip Rel", rack, new Vector3(0f, 0.10f, 0f), new Vector3(0.10f, 0.04f, spanLen - 0.4f), mint, false);

        // Crossbar rungs along the rail
        int rungs = Mathf.Max(3, Mathf.FloorToInt(spanLen / 1.4f));
        for (int i = 0; i <= rungs; i++)
        {
            float z = Mathf.Lerp(-spanLen * 0.46f, spanLen * 0.46f, (float)i / rungs);
            Box("Anak Tangga Gantung", rack, new Vector3(0f, -0.05f, z), new Vector3(1.1f, 0.07f, 0.08f), amber, false);
        }

        // Grounded entry & exit support posts with bolted baseplates
        Box("Tiang Gantung A", rack, new Vector3(0f, -1.35f, -spanLen * 0.5f), new Vector3(0.24f, 2.7f, 0.24f), steel, false);
        Box("Plat Gantung A", rack, new Vector3(0f, -2.66f, -spanLen * 0.5f), new Vector3(0.58f, 0.09f, 0.58f), trim, false);
        Box("Tiang Gantung B", rack, new Vector3(0f, -1.35f, spanLen * 0.5f), new Vector3(0.24f, 2.7f, 0.24f), steel, false);
        Box("Plat Gantung B", rack, new Vector3(0f, -2.66f, spanLen * 0.5f), new Vector3(0.58f, 0.09f, 0.58f), trim, false);

        // Generous grab trigger volume near the entry/rail
        var grabTrigger = MakeTrigger("Sensor Gantung", rack, new Vector3(0f, -0.35f, -spanLen * 0.15f),
            new Vector3(1.9f, 1.55f, spanLen * 0.72f), ParkourTrigger.Action.HangBar);
        grabTrigger.HangStart = grabTrigger.transform.InverseTransformPoint(startWorld);
        grabTrigger.HangEnd = grabTrigger.transform.InverseTransformPoint(endWorld);
    }

    private void BuildSwingingPendulum(Transform roof, float zLocal, float speed, float phase)
    {
        // Ninja Warrior swinging bumper: widened pillars & raised clearance so it NEVER clips the rooftop!
        var frame = Node("Gantry Pendulum", roof, new Vector3(0f, RoofHeight, zLocal));
        // Rangka selebar atap: dinding sisi (3.3 → tepi atap) menyisakan bukaan di tengah tempat bumper berayun.
        for (int side = -1; side <= 1; side += 2)
        {
            Box("Tiang Pendulum", frame, new Vector3(side * 4.6f, 2.8f, 0f), new Vector3(2.6f, 5.6f, 0.34f), steel, true);
            Box("Plat Pendulum", frame, new Vector3(side * 4.6f, 0.08f, 0f), new Vector3(2.8f, 0.16f, 0.72f), trim, true);
        }
        Box("Palang Atas Pendulum", frame, new Vector3(0f, 5.5f, 0f), new Vector3(11.8f, 0.30f, 0.38f), steel, true);
        Box("Strip Atas Pendulum", frame, new Vector3(0f, 5.68f, 0f), new Vector3(11.6f, 0.04f, 0.16f), mint);

        var pivot = Node("Pivot Pendulum", frame, new Vector3(0f, 5.35f, 0f));
        Box("Kabel Pendulum", pivot, new Vector3(0f, -1.85f, 0f), new Vector3(0.10f, 3.7f, 0.10f), trim);

        var bumper = Node("Bumper Pendulum", pivot, new Vector3(0f, -3.72f, 0f));
        Cylinder("Tabung Bumper", bumper, Vector3.zero, new Vector3(1.28f, 0.65f, 1.28f), amber);
        Cylinder("Ring Bumper", bumper, Vector3.zero, new Vector3(1.36f, 0.14f, 1.36f), steel);
        var hitCol = bumper.gameObject.AddComponent<BoxCollider>();
        hitCol.size = new Vector3(1.32f, 1.28f, 1.32f);
        hitCol.isTrigger = true;
        Kinematic(bumper.gameObject).interpolation = RigidbodyInterpolation.Interpolate;
        var trigger = bumper.gameObject.AddComponent<ParkourTrigger>();
        trigger.Effect = ParkourTrigger.Action.Hazard;
        trigger.KnockbackForce = 11.2f;

        ambientMotion.RegisterPendulum(pivot, 42f, speed, phase);
    }

    private void BuildHurdle(Transform roof, float zLocal)
    {
        // Waist-high vault barrier (0.82m tall): players can jump over OR trigger smooth Vector-style speed vault!
        var hurdle = Node("Hurdle Vault", roof, new Vector3(0f, RoofHeight, zLocal));
        // Selebar atap: pemain wajib melompat / vault melewatinya, tidak bisa mengitari dari pinggir.
        Box("Balok Hurdle", hurdle, new Vector3(0f, 0.41f, 0f), new Vector3(11.8f, 0.82f, 0.40f), steel, true);
        Box("Strip Atas Hurdle", hurdle, new Vector3(0f, 0.84f, 0f), new Vector3(11.88f, 0.09f, 0.46f), amber);
        Box("Aksen Depan Hurdle", hurdle, new Vector3(0f, 0.42f, -0.22f), new Vector3(11.4f, 0.14f, 0.04f), mint);
        for (int side = -1; side <= 1; side += 2)
            Box("Kaki Hurdle", hurdle, new Vector3(side * 5.5f, 0.12f, 0f), new Vector3(0.45f, 0.24f, 0.65f), trim, true);
        MakeTrigger("Sensor Vault", hurdle, new Vector3(0f, 0.52f, -0.45f), new Vector3(11.6f, 1.05f, 0.85f),
            ParkourTrigger.Action.Vault);
        Sign(hurdle, new Vector3(0f, 0.48f, -0.28f), "VAULT / JUMP", false);
    }

    private void BuildSlideBarrier(Transform roof, float zLocal, float depth = 0.42f)
    {
        bool tunnel = depth > 1f;                                   // terowongan: harus meluncur sepanjang depth
        float front = tunnel ? depth * 0.5f + 0.02f : 0.22f;        // bidang depan untuk strip penanda
        float aksenZ = tunnel ? front : 0.18f;
        // Overhead steel gantry with 1.12m clearance: blocks standing (1.74m), lets slide (0.88m) pass cleanly.
        var barrier = Node("Palang Slide", roof, new Vector3(0f, RoofHeight, zLocal));
        // Selebar atap: satu-satunya jalan adalah meluncur (slide) di bawah balok.
        for (int side = -1; side <= 1; side += 2)
        {
            Box("Tiang Slide", barrier, new Vector3(side * 5.62f, 1.35f, 0f), new Vector3(0.28f, 2.7f, tunnel ? depth : 0.34f), steel, true);
            Box("Kaki Slide", barrier, new Vector3(side * 5.6f, 0.10f, 0f), new Vector3(0.46f, 0.20f, tunnel ? depth + 0.2f : 0.56f), trim, true);
            Box("Aksen Tiang", barrier, new Vector3(side * 5.46f, 0.65f, -aksenZ), new Vector3(0.08f, 0.9f, 0.04f), mint);
        }

        // Main blocking overhead beam: bottom at local y = 1.12m, top at y = 2.62m (no repetitive sign spam!)
        Box("Balok Atas Slide", barrier, new Vector3(0f, 1.87f, 0f), new Vector3(11.8f, 1.50f, depth), steel, true);
        Box("Strip Bawah Slide", barrier, new Vector3(0f, 1.15f, -front), new Vector3(11.4f, 0.14f, 0.04f), amber);
        Box("Strip Atas Slide", barrier, new Vector3(0f, 2.55f, -front), new Vector3(11.4f, 0.09f, 0.04f), amber);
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

        // Lengan menyapu radius 4.45 m; dinding mulai 4.55 m sampai tepi atap sehingga pinggir tidak bisa dipakai lewat.
        BuildSideWalls(roof, 4.55f, -0.55f, 0.5f);
    }

    private void BuildSideWalls(Transform parent, float innerHalfWidth, float zLocal, float depth)
    {
        float width = RoofEdge - innerHalfWidth;
        float centerX = (RoofEdge + innerHalfWidth) * 0.5f;
        for (int side = -1; side <= 1; side += 2)
            Box("Dinding Pembatas", parent, new Vector3(side * centerX, RoofHeight + SideWallHeight * 0.5f, zLocal),
                new Vector3(width, SideWallHeight, depth), trim, true);
    }

    private void BuildPlatform(Transform from, Transform to, float speed, float waitTime)
    {
        Vector3 dir = to.position - from.position;
        dir.y = 0f;
        Vector3 norm = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        float maxComp = Mathf.Max(Mathf.Abs(norm.x), Mathf.Abs(norm.z));
        float edgeDist = 6.0f / Mathf.Max(0.1f, maxComp);
        float dockOffset = edgeDist + 2.3f;
        var start = Node("Dock A", from, new Vector3(norm.x * dockOffset, 0.26f, norm.z * dockOffset));
        var end = Node("Dock B", to, new Vector3(-norm.x * dockOffset, 0.26f, -norm.z * dockOffset));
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
        bounce.BounceSpeed = 19.6f;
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
        Sign(gate, new Vector3(0, 1.45f, -0.24f), "FINISH", false);
        Kinematic(gate.gameObject);
        var animator = portal.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = gateController;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        MakeTrigger("Sensor Gerbang", portal, new Vector3(0, 1.25f, -2.6f), new Vector3(5.6f, 2.5f, 2.2f),
            ParkourTrigger.Action.PortalApproach);
        MakeTrigger("Garis Finish", portal, new Vector3(0, 1.1f, 0.9f), new Vector3(3.8f, 2.2f, 1.4f), ParkourTrigger.Action.Portal);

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
            if (generatedAssets[index] == null) continue;
            if (Application.isPlaying) Destroy(generatedAssets[index]);
#if UNITY_EDITOR
            else if (!UnityEditor.EditorUtility.IsPersistent(generatedAssets[index])) DestroyImmediate(generatedAssets[index]);
#endif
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
        if (Application.isPlaying) Destroy(temp);
        else DestroyImmediate(temp);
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
