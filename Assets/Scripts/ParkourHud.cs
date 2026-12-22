using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class ParkourHud : IDisposable
{
    private static readonly Color Ink = new(0.035f, 0.105f, 0.155f, 0.94f);
    private static readonly Color Mist = new(0.69f, 0.81f, 0.85f);
    private static readonly Color Aqua = new(0.34f, 0.98f, 0.83f);
    private static readonly Color Paper = new(0.96f, 0.99f, 1f);
    private static readonly Color Gold = new(1f, 0.84f, 0.22f);
    private static readonly Color SlateStar = new(0.18f, 0.26f, 0.32f, 0.85f);
    private readonly TMP_FontAsset font;
    private readonly RectTransform safe;
    private readonly Sprite circle;
    private readonly Sprite starSprite;
    private readonly GameObject touchControls;
    private readonly GameObject help;
    private readonly GameObject victory;
    private readonly TMP_Text timeLabel;
    private readonly TMP_Text noticeLabel;
    private readonly TMP_Text resultsLabel;
    private readonly TMP_Text desktopHint;
    private readonly TMP_Text cameraModeLabel;
    private readonly TMP_Text nextLevelButtonLabel;
    private readonly TMP_Text starCaptionLabel;
    private readonly Image[] starImages = new Image[3];
    private readonly RectTransform[] starRects = new RectTransform[3];
    private readonly GameObject slideGaugeObj;
    private readonly Image slideGaugeFill;
    private readonly PlayerController boundPlayer;
    private readonly CanvasGroup noticeGroup;
    private readonly Image respawnFlash;
    private float targetNoticeAlpha;
    private float flashAlpha;
    private float scorePulse;
    private float victoryAnimTime;
    private int earnedStars;
    private bool victoryAnimActive;
    private bool modalOpen;
    private bool disposed;

    public TMP_Text ScoreLabel { get; }
    public ParkourTouchLook TouchLook { get; }
    public Joystick Joystick { get; }

    public ParkourHud(ParkourRun run, PlayerController player, TMP_FontAsset fontAsset,
        GameObject joystickPrefab, RenderTexture radarTexture)
    {
        font = fontAsset;
        boundPlayer = player;
        circle = CreateCircle();
        starSprite = CreateStarSprite();
        var canvas = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        safe = Rect("Safe Area", canvas.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<MobileUIDemo.SafeAreaHandler>();

        var swipe = Rect("Swipe Kamera", safe);
        Stretch(swipe, new Vector2(0.48f, 0f), Vector2.one);
        Image(swipe, Color.clear).raycastTarget = true;
        TouchLook = swipe.gameObject.AddComponent<ParkourTouchLook>();

        Vector2 left = Vector2.up;
        Vector2 right = Vector2.one;
        var stats = Rect("Skor, Koin dan Timer", safe, left, left, new Vector2(24, -22), new Vector2(272, 152));
        Image(stats, Ink);
        Image(Rect("Aksen HUD", stats, left, left, Vector2.zero, new Vector2(3, 152)), Aqua);
        Label("Judul", stats, $"LV {run.LevelNumber:00}  ·  {run.LevelTitle}", 14, Aqua, left, left, new Vector2(15, -10), new Vector2(248, 22), true);
        ScoreLabel = Label("Skor dan Kolektibel", stats, "", 20, Paper, left, left, new Vector2(15, -40), new Vector2(246, 56), true);
        timeLabel = Label("Timer", stats, string.Empty, 16, Mist, left, left, new Vector2(15, -108), new Vector2(244, 22), true);
        UpdateTime(0);

        Button("Restart", safe, right, right, new Vector2(-24, -22), new Vector2(106, 48), run.Restart);
        Button("?", safe, right, right, new Vector2(-138, -22), new Vector2(48, 48), run.ToggleHelp);
        cameraModeLabel = Button(player.IsThirdPerson ? "3P" : "1P", safe, right, right, new Vector2(-194, -22), new Vector2(54, 48), player.ToggleCameraMode);
        player.CameraModeChanged += OnCameraModeChanged;

        var radar = Rect("Radar", safe, right, right, new Vector2(-24, -80), new Vector2(158, 158));
        Image(radar, new Color(0.17f, 0.4f, 0.45f, 0.94f), circle);
        var mask = Rect("Mask Radar", radar, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(148, 148));
        Image(mask, Color.white, circle);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var raw = Rect("Peta Rooftop", mask);
        Stretch(raw);
        var map = raw.gameObject.AddComponent<RawImage>();
        map.texture = radarTexture;
        map.raycastTarget = false;
        Vector2 center = Vector2.one * 0.5f;
        Label("Arah Pemain", radar, "▲", 11, Paper, center, center, new Vector2(0, 10), new Vector2(16, 16), true).alignment = TextAlignmentOptions.Center;
        Image(Rect("Outline Penanda Pemain", radar, center, center, Vector2.zero, new Vector2(13, 13)), Paper, circle);
        Image(Rect("Penanda Pemain", radar, center, center, Vector2.zero, new Vector2(9, 9)), new Color(1f, 0.29f, 0.31f), circle);

        var reticle = Rect("Crosshair", safe, center, center, Vector2.zero, new Vector2(6, 6));
        Image(reticle, new Color(1f, 1f, 1f, 0.8f), circle);

        // Minimal slide duration / cooldown bar below crosshair
        var gaugeBg = Rect("Slide Gauge", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 96), new Vector2(140, 6));
        Image(gaugeBg, new Color(0.03f, 0.08f, 0.12f, 0.72f));
        var gaugeFillRect = Rect("Fill", gaugeBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(140, 6));
        slideGaugeFill = Image(gaugeFillRect, Aqua);
        slideGaugeObj = gaugeBg.gameObject;
        slideGaugeObj.SetActive(false);

        var bottom = new Vector2(0.5f, 0f);
        var notice = Rect("Status", safe, bottom, bottom, new Vector2(0, 45), new Vector2(550, 40));
        Image(notice, Ink);
        noticeGroup = notice.gameObject.AddComponent<CanvasGroup>();
        noticeGroup.alpha = 0f;
        noticeGroup.blocksRaycasts = false;
        noticeGroup.interactable = false;
        noticeLabel = Label("Notifikasi", notice, "", 18, Paper, center, center, Vector2.zero, new Vector2(532, 34), true);
        noticeLabel.alignment = TextAlignmentOptions.Center;
        SetNotice(string.Empty);

        desktopHint = Label("Petunjuk Desktop", safe, "WASD gerak  •  Shift lari  •  Spasi lompat  •  C/Ctrl slide  •  V 1P/3P  •  H level",
            14, Paper, bottom, bottom, new Vector2(0, 17), new Vector2(760, 20));
        desktopHint.alignment = TextAlignmentOptions.Center;
        var outline = desktopHint.gameObject.AddComponent<Shadow>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1f, -1f);

        var controls = Rect("Kontrol Sentuh", safe);
        Stretch(controls);
        touchControls = controls.gameObject;
        var joystick = Object.Instantiate(joystickPrefab, controls);
        // Match the centered pivot used by the joystick when it starts.
        var joystickRect = (RectTransform)joystick.transform;
        SetRect(joystickRect, Vector2.zero, center, new Vector2(106, 106), new Vector2(140, 140));
        Joystick = joystick.GetComponent<Joystick>();
        Joystick.HandleRange = 0.5f;
        if (joystickRect.Find("Handle") is RectTransform handle)
            handle.sizeDelta = new Vector2(64, 64);

        var jump = Rect("Lompat", controls, Vector2.right, Vector2.right, new Vector2(-36, 36), new Vector2(105, 105));
        Image(jump, new Color(0.025f, 0.19f, 0.24f, 0.87f), circle).raycastTarget = true;
        Image(Rect("Lingkaran Lompat", jump, center, center, Vector2.zero, new Vector2(86, 86)), new Color(0.055f, 0.33f, 0.37f, 0.96f), circle);
        Label("Ikon", jump, "▲", 22, Aqua, center, center, new Vector2(0, 11), new Vector2(64, 26), true).alignment = TextAlignmentOptions.Center;
        Label("Teks", jump, "LOMPAT", 13, Paper, center, center, new Vector2(0, -13), new Vector2(76, 22), true).alignment = TextAlignmentOptions.Center;
        var press = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        press.callback.AddListener(_ => player.QueueJump());
        jump.gameObject.AddComponent<EventTrigger>().triggers.Add(press);

        var slideBtn = Rect("Slide", controls, Vector2.right, Vector2.right, new Vector2(-158, 36), new Vector2(88, 88));
        Image(slideBtn, new Color(0.025f, 0.19f, 0.24f, 0.87f), circle).raycastTarget = true;
        Image(Rect("Lingkaran Slide", slideBtn, center, center, Vector2.zero, new Vector2(70, 70)), new Color(0.18f, 0.26f, 0.34f, 0.96f), circle);
        Label("Ikon Slide", slideBtn, "▼", 18, Aqua, center, center, new Vector2(0, 10), new Vector2(54, 22), true).alignment = TextAlignmentOptions.Center;
        Label("Teks Slide", slideBtn, "SLIDE", 12, Paper, center, center, new Vector2(0, -11), new Vector2(64, 20), true).alignment = TextAlignmentOptions.Center;
        var slidePress = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        slidePress.callback.AddListener(_ => player.TriggerSlide());
        slideBtn.gameObject.AddComponent<EventTrigger>().triggers.Add(slidePress);

        var helpPanel = Modal("Bantuan", $"Cara bermain  ·  LV {run.LevelNumber:00}", new Vector2(650, 412), out help);
        Label("Instruksi", helpPanel,
            $"Kumpulkan semua koin untuk membuka portal di rooftop tertinggi.\n\n" +
            "HP   Joystick untuk bergerak, tombol Lompat & Slide, geser kanan untuk melihat.\n" +
            "PC   WASD gerak, Shift lari, Spasi lompat, C/Ctrl slide, V ganti 1P/3P.\n" +
            "Klik kanan untuk mengunci mouse, Esc untuk melepas.\n\n" +
            "Radar   Titik merah = kamu. Titik kuning = koin.",
            18, Paper, left, left, new Vector2(32, -74), new Vector2(586, 178)).alignment = TextAlignmentOptions.TopLeft;

        Label("Pilih Level Label", helpPanel, "PILIH LEVEL", 14, Aqua, left, left, new Vector2(32, -274), new Vector2(220, 22), true);
        for (int lvl = 1; lvl <= ParkourLevelCatalog.MaxLevel; lvl++)
        {
            int targetLevel = lvl;
            bool isCurrent = lvl == run.LevelNumber;
            var lbl = Button($"LV {lvl}", helpPanel, left, left, new Vector2(32 + (lvl - 1) * 90, -304), new Vector2(82, 48),
                () => run.LoadLevel(targetLevel));
            lbl.color = isCurrent ? Aqua : Paper;
        }
        Button("Lanjut", helpPanel, Vector2.right, Vector2.right, new Vector2(-28, 22), new Vector2(118, 48), run.ToggleHelp);

        var victoryPanel = Modal("Hasil", "Level selesai", new Vector2(500, 412), out victory);
        for (int i = 0; i < 3; i++)
        {
            float offsetX = (i - 1) * 92f;
            var starRect = Rect($"Star {i + 1}", victoryPanel, new Vector2(0.5f, 1f), center, new Vector2(offsetX, -118f), new Vector2(72, 72));
            starImages[i] = Image(starRect, SlateStar, starSprite);
            starRects[i] = starRect;
            starRect.localScale = Vector3.zero;
        }

        starCaptionLabel = Label("Rating Label", victoryPanel, "", 16, Gold, new Vector2(0.5f, 1f), center, new Vector2(0, -172f), new Vector2(420, 26), true);
        starCaptionLabel.alignment = TextAlignmentOptions.Center;

        resultsLabel = Label("Statistik Akhir", victoryPanel, "", 21, Paper, left, left, new Vector2(42, -196), new Vector2(416, 118));
        resultsLabel.alignment = TextAlignmentOptions.Center;
        Button("Ulangi", victoryPanel, Vector2.zero, Vector2.zero, new Vector2(32, 24), new Vector2(124, 48), run.Restart);
        nextLevelButtonLabel = Button("Level Berikutnya", victoryPanel, Vector2.right, Vector2.right, new Vector2(-32, 24), new Vector2(204, 48), run.NextLevel);

        var flashRect = Rect("Flash Respawn", canvas.transform);
        Stretch(flashRect);
        respawnFlash = Image(flashRect, new Color(0.08f, 0.25f, 0.30f, 0f));
        respawnFlash.gameObject.SetActive(false);

        UpdateInputMode();
    }

    public void UpdateInputMode()
    {
        bool touch = UnityEngine.Device.Application.isMobilePlatform || Touchscreen.current != null;
        TouchLook.gameObject.SetActive(touch && !modalOpen);
        touchControls.SetActive(touch && !modalOpen);
        desktopHint.gameObject.SetActive(!touch && !modalOpen);
    }

    public void SetHelp(bool visible)
    {
        modalOpen = visible;
        help.SetActive(visible);
        UpdateInputMode();
    }

    public void ShowVictory(string results, int stars, bool hasNextLevel)
    {
        modalOpen = true;
        earnedStars = Mathf.Clamp(stars, 0, 3);
        victoryAnimTime = 0f;
        victoryAnimActive = true;
        resultsLabel.text = results;
        if (starCaptionLabel != null)
        {
            starCaptionLabel.text = earnedStars switch
            {
                3 => "3 / 3 BINTANG  ·  LUAR BIASA!",
                2 => "2 / 3 BINTANG  ·  HEBAT!",
                1 => "1 / 3 BINTANG  ·  BAGUS!",
                _ => "0 / 3 BINTANG  ·  KUMPULKAN KOIN!"
            };
            starCaptionLabel.color = earnedStars > 0 ? Gold : Mist;
        }
        for (int i = 0; i < 3; i++)
        {
            if (starImages[i] != null) starImages[i].color = SlateStar;
            if (starRects[i] != null) starRects[i].localScale = Vector3.zero;
        }
        if (nextLevelButtonLabel != null)
            nextLevelButtonLabel.text = hasNextLevel ? "Level Berikutnya" : "Ulang dari LV 1";
        victory.SetActive(true);
        UpdateInputMode();
    }

    public void PulseScoreLabel()
    {
        scorePulse = 1f;
    }

    public void UpdateSlideGauge(float remainingNorm, float cooldownNorm)
    {
        if (slideGaugeObj == null || slideGaugeFill == null) return;
        bool active = remainingNorm > 0.01f;
        bool cooling = !active && cooldownNorm > 0.01f;
        bool visible = !modalOpen && (active || cooling);
        if (slideGaugeObj.activeSelf != visible)
            slideGaugeObj.SetActive(visible);
        if (!visible) return;

        float ratio = active ? remainingNorm : (1f - cooldownNorm);
        slideGaugeFill.rectTransform.sizeDelta = new Vector2(140f * Mathf.Clamp01(ratio), 6f);
        slideGaugeFill.color = active ? Aqua : new Color(0.55f, 0.72f, 0.80f, 0.75f);
    }

    public void SetNotice(string text)
    {
        if (text.Length != 0 && noticeLabel.text != text)
            noticeLabel.text = text;
        targetNoticeAlpha = text.Length != 0 ? 1f : 0f;
        if (targetNoticeAlpha > 0f)
            noticeGroup.gameObject.SetActive(true);
    }

    public void TriggerRespawnFlash()
    {
        flashAlpha = 0.72f;
        respawnFlash.gameObject.SetActive(true);
        respawnFlash.color = new Color(0.08f, 0.28f, 0.34f, flashAlpha);
    }

    public void TickAnimations(float deltaTime)
    {
        float dt = Mathf.Min(deltaTime, 0.05f);
        if (!Mathf.Approximately(noticeGroup.alpha, targetNoticeAlpha))
        {
            noticeGroup.alpha = Mathf.MoveTowards(noticeGroup.alpha, targetNoticeAlpha, dt * 6f);
            if (noticeGroup.alpha <= 0.001f && targetNoticeAlpha <= 0f)
                noticeGroup.gameObject.SetActive(false);
        }

        if (flashAlpha > 0f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 2.1f);
            respawnFlash.color = new Color(0.08f, 0.28f, 0.34f, flashAlpha);
            if (flashAlpha <= 0.001f)
                respawnFlash.gameObject.SetActive(false);
        }

        if (scorePulse > 0f && ScoreLabel != null)
        {
            scorePulse = Mathf.MoveTowards(scorePulse, 0f, dt * 5.2f);
            float scale = 1f + Mathf.Sin(scorePulse * Mathf.PI) * 0.14f;
            ScoreLabel.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        if (victoryAnimActive)
        {
            victoryAnimTime += dt;
            for (int i = 0; i < 3; i++)
            {
                float delay = 0.18f + i * 0.28f;
                float t = Mathf.Clamp01((victoryAnimTime - delay) / 0.36f);
                if (t <= 0f) continue;

                // Overshoot back-out easing for crisp rewarding star pop-in
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float inv = t - 1f;
                float eased = 1f + c3 * inv * inv * inv + c1 * inv * inv;

                if (starRects[i] != null)
                {
                    float s = Mathf.Max(0f, eased);
                    starRects[i].localScale = new Vector3(s, s, 1f);
                }
                if (starImages[i] != null && i < earnedStars && t > 0.1f)
                    starImages[i].color = Gold;
            }
            if (victoryAnimTime > 1.4f)
                victoryAnimActive = false;
        }
    }

    public void UpdateTime(int wholeSeconds)
    {
        timeLabel.text = $"WAKTU   {wholeSeconds / 60:00}:{wholeSeconds % 60:00}";
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (boundPlayer != null)
            boundPlayer.CameraModeChanged -= OnCameraModeChanged;
        if (circle != null)
        {
            if (circle.texture != null) Object.Destroy(circle.texture);
            Object.Destroy(circle);
        }
        if (starSprite != null)
        {
            if (starSprite.texture != null) Object.Destroy(starSprite.texture);
            Object.Destroy(starSprite);
        }
    }

    private void OnCameraModeChanged(bool isThirdPerson)
    {
        if (cameraModeLabel != null)
            cameraModeLabel.text = isThirdPerson ? "3P" : "1P";
    }

    private RectTransform Modal(string name, string title, Vector2 size, out GameObject overlay)
    {
        var frame = Rect(name, safe);
        Stretch(frame);
        Image(frame, new Color(0.018f, 0.06f, 0.09f, 0.73f)).raycastTarget = true;
        Vector2 center = Vector2.one * 0.5f;
        var panel = Rect("Panel", frame, center, center, Vector2.zero, size);
        Image(panel, Ink);
        Image(Rect("Aksen", panel, Vector2.up, Vector2.up, Vector2.zero, new Vector2(size.x, 4)), Aqua);
        Label("Judul", panel, title, 31, Aqua, Vector2.up, Vector2.up, new Vector2(30, -21), new Vector2(size.x - 60, 44), true);
        overlay = frame.gameObject;
        overlay.SetActive(false);
        return panel;
    }

    private TMP_Text Button(string text, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, UnityAction action)
    {
        var rect = Rect(text, parent, anchor, pivot, position, size);
        var image = Image(rect, Ink);
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.35f, 1.4f, 1f);
        colors.pressedColor = new Color(0.7f, 0.85f, 0.9f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(action);
        Vector2 center = Vector2.one * 0.5f;
        var label = Label("Teks", rect, text, 18, Paper, center, center, Vector2.zero, size, true);
        label.alignment = TextAlignmentOptions.Center;
        return label;
    }

    private TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
        Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 rectSize, bool bold = false)
    {
        var rect = Rect(name, parent, anchor, pivot, position, rectSize);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }

    private static Image Image(RectTransform rect, Color color, Sprite sprite = null)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rect = Rect(name, parent);
        SetRect(rect, anchor, pivot, pos, size);
        return rect;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect, Vector2? min = null, Vector2? max = null)
    {
        rect.anchorMin = min ?? Vector2.zero;
        rect.anchorMax = max ?? Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Sprite CreateCircle()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(half - 1.5f - distance)));
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
    }

    private static Sprite CreateStarSprite()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        float outerR = half * 0.90f;
        float innerR = half * 0.39f;

        Vector2[] verts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = (i % 2 == 0) ? outerR : innerR;
            verts[i] = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
        }

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
            float minEdgeDist = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                Vector2 a = verts[j];
                Vector2 b = verts[i];
                if (((a.y > p.y) != (b.y > p.y)) &&
                    (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-6f) + a.x))
                    inside = !inside;

                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float d = (p - (a + ab * t)).magnitude;
                if (d < minEdgeDist) minEdgeDist = d;
            }

            float signedDist = inside ? minEdgeDist : -minEdgeDist;
            float alpha = Mathf.Clamp01(0.5f + signedDist * 0.55f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
    }
}
