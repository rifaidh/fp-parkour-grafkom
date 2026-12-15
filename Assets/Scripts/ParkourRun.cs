using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ParkourRun : MonoBehaviour
{
    public Transform InitialSpawn { private get; set; }
    public Animator Gate { private get; set; }
    public ParticleSystem PortalAura { private get; set; }
    public ParticleSystem CoinSparkles { private get; set; }
    public Light PortalLight { private get; set; }
    public ParkourHud Hud { private get; set; }
    public float FallHeight { private get; set; } = -20f;

    private static readonly int GateOpen = Animator.StringToHash("Open");
    private PlayerController player;
    private PlayerScore score;
    private Transform checkpoint;
    private int checkpointNumber;
    private float elapsed;
    private float toastUntil;
    private string pendingRespawn;
    private bool paused;
    private bool finished;
    private bool restoreCursorLock;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        score = GetComponent<PlayerScore>();
    }

    private void Start()
    {
        checkpoint = InitialSpawn;
        score.CoinCollected += OnCoinCollected;
        ShowMessage("Kumpulkan 4 koin untuk membuka portal.", 5f);
    }

    private void Update()
    {
        var keys = Keyboard.current;
        if (keys?.rKey.wasPressedThisFrame == true)
        {
            Restart();
            return;
        }

        if (keys?.hKey.wasPressedThisFrame == true)
            ToggleHelp();

        if (!paused && !finished)
        {
            elapsed += Time.deltaTime;
            Hud.UpdateTime(FormatTime(elapsed));

            if (transform.position.y < FallHeight)
                RequestRespawn("Kamu jatuh ke awan.");

            if (pendingRespawn != null)
            {
                player.Respawn(checkpoint ?? InitialSpawn);
                ShowMessage(pendingRespawn + (checkpointNumber > 0 ? " Kembali ke checkpoint." : " Kembali ke awal."), 3f);
                pendingRespawn = null;
            }
        }

        if (Time.unscaledTime >= toastUntil)
            Hud.SetNotice(string.Empty);
    }

    public void SetCheckpoint(int number, Transform spawn)
    {
        if (number <= checkpointNumber || finished || pendingRespawn != null) return;
        checkpoint = spawn;
        checkpointNumber = number;
        ShowMessage($"Checkpoint {number} aktif.", 2.6f);
    }

    public void RequestRespawn(string message)
    {
        if (!finished && !paused && pendingRespawn == null)
            pendingRespawn = message;
    }

    public void ToggleHelp()
    {
        if (finished) return;

        paused = !paused;
        if (paused)
        {
            restoreCursorLock = Cursor.lockState == CursorLockMode.Locked;
            PlayerController.SetCursorLocked(false);
        }

        Time.timeScale = paused ? 0f : 1f;
        player.SetControlsPaused(paused);
        Hud.SetHelp(paused);
        if (!paused && restoreCursorLock)
            PlayerController.SetCursorLocked(true);
    }

    public void ApproachFinish()
    {
        if (!score.HasAllCoins)
            ShowMessage($"Portal terkunci. Sisa {score.TotalCollectibles - score.Collected} koin.", 3f);
    }

    public void EnterFinish()
    {
        if (paused || finished || pendingRespawn != null) return;

        if (!score.HasAllCoins) return;

        finished = true;
        player.SetControlsPaused(true);
        PlayerController.SetCursorLocked(false);
        Hud.ShowVictory($"Skor {score.Score}\nKolektibel {score.Collected}/{score.TotalCollectibles}\nWaktu {FormatTime(elapsed)}");
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        PlayerController.SetCursorLocked(false);
        score.RestartLevel();
    }

    private void OnCoinCollected(Vector3 position)
    {
        for (int index = 0; index < 22; index++)
        {
            var emission = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = Random.insideUnitSphere * 3.4f + Vector3.up * 1.6f,
                startColor = new Color(1f, 0.78f, 0.22f)
            };
            CoinSparkles.Emit(emission, 1);
        }

        if (!score.HasAllCoins) return;
        Gate.SetBool(GateOpen, true);
        PortalLight.color = new Color(0.22f, 1f, 0.8f);
        PortalAura.Play();
        ShowMessage("Portal terbuka. Lanjut ke gerbang di atap tertinggi.", 5f);
    }

    private void OnDestroy()
    {
        if (score != null) score.CoinCollected -= OnCoinCollected;
        if (paused) Time.timeScale = 1f;
    }

    private void ShowMessage(string message, float duration)
    {
        Hud.SetNotice(message);
        toastUntil = Time.unscaledTime + duration;
    }

    private static string FormatTime(float seconds)
    {
        int wholeSeconds = Mathf.FloorToInt(seconds);
        return $"{wholeSeconds / 60:00}:{wholeSeconds % 60:00}";
    }
}
