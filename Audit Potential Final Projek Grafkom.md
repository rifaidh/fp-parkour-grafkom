# Audit Potential Final Projek Grafkom

**Proyek:** Skyscraper Parkour 3D (`fp-parkour-grafkom`)  
**Engine & Pipeline:** Unity `6000.6.10f1` — Universal Render Pipeline (URP `17.6.0`)  
**Tanggal Audit:** 19 Desember 2026  
**Standar Evaluasi:** **End-to-End Precision** (4 Pilar Utama)

---

## Ringkasan Eksekutif

Secara fondasi gameplay, proyek **Skyscraper Parkour 3D** sudah berjalan rapi, ringkas (14 skrip C# dan 1 shader kustom), memiliki *coyote time* & *jump buffering*, serta sudah menerapkan manajemen kepemilikan aset dasar (`Own(...)` + `OnDestroy()`). Namun, sebagai **Final Project Mata Kuliah Grafika Komputer** dengan standar **End-to-End Precision**, masih terdapat celah signifikan di tiga area besar:

1. **Konten Grafika Komputer masih tipis:** Mayoritas visual masih mengandalkan material URP `Lit`/`Unlit` bawaan dan `GameObject.CreatePrimitive`, dengan hanya 1 shader kustom sederhana ([ParkourParticles.shader](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Shaders/ParkourParticles.shader)).
2. **Pemborosan performa low-level & GC allocation:** Alokasi string setiap frame di timer HUD, `DepthTexture`/`OpaqueTexture` aktif tanpa digunakan pada PC RP Asset, `MinimapRT` menghasilkan mipmap tiap frame, `Physics.SyncTransforms()` dipanggil setiap frame platform bergerak, serta puluhannya primitive dibuat dengan collider yang langsung dihancurkan.
3. **Arsitektur terlalu terpusat (violates SRP):** [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs) bertindak sebagai *God Class* yang merakit seluruh dunia, pencahayaan, partikel, player, kamera, minimap, dan HUD secara prosedural saat `Awake()`.

### Skor Kematangan Saat Ini per Pilar

| Pilar End-to-End Precision | Estimasi Saat Ini | Potensi Utama |
| :--- | :---: | :--- |
| 1. Optimasi Low-Level & Zero-Memory Leak | **6.0 / 10** | Hilangkan GC tiap frame, matikan RP pass tak terpakai, batching geometri, optimasi shader awan & tekstur. |
| 2. Clean Architecture & Full-Control | **5.0 / 10** | Dekomposisi `ParkourLevel`, hapus lookup string, event-driven decoupling, data-driven config (`ScriptableObject`), perbanyak kontrol shader/pipeline kustom. |
| 3. Pixel-Perfect & Zero-Latency UX | **6.5 / 10** | Perbaiki skala UI `CanvasScaler`, resolusi ikon radar, arah hadap pemain di minimap, pause `Esc`, audio & feedback visual. |
| 4. Deterministic & Single-Responsibility Code | **5.5 / 10** | Sinkronkan loop fisika (`Update` vs `FixedUpdate`), stabilkan integrasi lompatan, pecah `ParkourTrigger` & `ParkourRun`. |

---

## 1. Optimasi Low-Level & Zero-Memory Leak

### Temuan Kritis & Menengah

#### 1.1 GC Allocation Setiap Frame pada Timer HUD
* **Lokasi:** [ParkourRun.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourRun.cs#L53-L54), [ParkourRun.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourRun.cs#L160-L164), [ParkourHud.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourHud.cs#L157-L161)
* **Masalah:** `FormatTime(elapsed)` membuat string baru (`$"{wholeSeconds / 60:00}:{wholeSeconds % 60:00}"`) **setiap frame**, lalu `Hud.UpdateTime()` kembali menggabungkan string `"WAKTU   " + text` **setiap frame**, meskipun angka detik tidak berubah.
* **Solusi:** Simpan `private int lastWholeSecond = -1;` di `ParkourRun` dan hanya panggil `Hud.UpdateTime(wholeSeconds)` ketika `wholeSeconds != lastWholeSecond`. Lebih baik lagi, gunakan `TMP_Text.SetText("WAKTU   {0:00}:{1:00}", mins, secs)` agar **zero GC allocation**.

#### 1.2 Kepemilikan Aset Lintas Kelas & Skybox Tidak Dipulihkan
* **Lokasi:** [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L114-L117), [ParkourLevel.Visuals.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.Visuals.cs#L30-L38), [ParkourHud.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourHud.cs#L244-L259)
* **Masalah:**
  * `ParkourHud.CreateCircle()` mengalokasikan `Texture2D` dan `Sprite`, tetapi penghancurannya (`Own(...)`) dilakukan dari luar oleh `ParkourLevel`. Jika `ParkourHud` dipakai ulang tanpa `ParkourLevel`, akan terjadi **memory leak GPU/CPU**.
  * `RenderSettings.skybox` ditimpa dengan instance material baru (`Own(new Material(RenderSettings.skybox))`), namun `OnDestroy()` tidak memulihkan skybox asli sebelum menghancurkan instance tersebut.
* **Solusi:**
  * Implementasikan `IDisposable` pada `ParkourHud` untuk mengelola dan menghancurkan `circle.texture` serta `circle`.
  * Simpan `private Material originalSkybox;` sebelum menimpa, lalu kembalikan `RenderSettings.skybox = originalSkybox;` pada `OnDestroy()`.

#### 1.3 Render Pass & Fitur URP Tidak Terpakai di `PC_RPAsset.asset`
* **Lokasi:** [PC_RPAsset.asset](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Settings/PC_RPAsset.asset#L22-L23), [PC_RPAsset.asset](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Settings/PC_RPAsset.asset#L49-L50)
* **Masalah:**
  * `m_RequireDepthTexture: 1` dan `m_RequireOpaqueTexture: 1` aktif padahal **tidak ada shader di proyek ini yang membaca `_CameraDepthTexture` atau `_CameraOpaqueTexture`**. Ini memaksa GPU melakukan *depth pre-pass* dan *full-screen color copy* setiap frame secara sia-sia.
  * `m_AdditionalLightShadowsSupported: 1` dengan resolusi atlas `2048` aktif, padahal semua `Light` tambahan (point light) dibuat dengan `shadows = LightShadows.None` ([ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L419)).
* **Solusi:** Matikan kedua flag tersebut (kecuali jika nantinya benar-benar digunakan untuk fitur grafika seperti *soft particles*, *depth-based fog*, atau *water/portal refraction*), dan matikan `AdditionalLightShadows` jika point light tetap tanpa bayangan.

#### 1.4 Overhead `MinimapRT` dan Kamera Radar
* **Lokasi:** [MinimapRT.renderTexture](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scenes/MinimapRT.renderTexture#L15-L22), [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L97-L110)
* **Masalah:**
  * `m_GenerateMips: 1` aktif pada `RenderTexture` 256×256 yang dirender ulang setiap frame (bahkan ketika game sedang di-pause atau menang).
  * `m_DepthStencilFormat: 94` mengalokasikan buffer depth-stencil penuh padahal seluruh objek di layer `Minimap` adalah siluet *unlit* datar.
* **Solusi:** Set `m_GenerateMips: 0`, dan matikan `radarCamera.enabled = false` saat `paused` atau `finished` (atau cukup render saat pemain/platform bergerak).

#### 1.5 Pembuatan Primitif, Collider Terbuang & Batching
* **Lokasi:** [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L135-L144), [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L374-L390)
* **Masalah:**
  * `Shape()` memanggil `GameObject.CreatePrimitive(type)` (otomatis menambah `BoxCollider`/`CapsuleCollider`) lalu langsung mematikannya dan memanggil `Destroy(collider)` untuk semua objek dekoratif.
  * `BuildCity()` membuat 44 gedung *skyline* lalu mematikan semua collider-nya saat runtime.
  * Tidak ada `StaticBatchingUtility.Combine()` pada geometri statis atap & kota.
* **Solusi:** Buat helper `MeshObject` yang hanya memasang `MeshFilter` + `MeshRenderer` dengan shared mesh cube/cylinder tanpa membuat `Collider` sementara. Untuk *skyline* dekoratif, gunakan prefab tanpa collider dan/atau GPU Instancing / `Graphics.RenderMeshInstanced`.

#### 1.6 Overdraw Partikel Awan & Shader Tanpa Instancing
* **Lokasi:** [ParkourLevel.Visuals.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.Visuals.cs#L40-L68), [ParkourParticles.shader](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Shaders/ParkourParticles.shader)
* **Masalah:** `Lautan Awan` memunculkan hingga 126 billboard horizontal berukuran 23–48 unit dengan `Blend SrcAlpha OneMinusSrcAlpha`, menghasilkan tumpukan overdraw berat di GPU mobile. `ParkourParticles.shader` belum mendukung fog maupun *soft particles*.
* **Solusi:** Kurangi `maxParticles` atau batasi area distribusi di dekat jalur lompat; tambahkan dukungan *distance fog* dan *alpha cutout/discard* untuk piksel sangat transparan (atau *depth fade* jika depth texture memang diaktifkan untuk efek visual).

#### 1.7 Optimasi Tekstur & Pembersihan Aset/Package
* `Concrete042A_1K-PNG_NormalGL.png` berukuran **5.5 MB** di disk tanpa *platform compression override* di `.meta` (masih default `maxTextureSize: 2048`). Kompres ke format platform (BC5/BC7 di PC, ASTC/ETC2 di Android) dan set `maxTextureSize: 1024`.
* Hapus atau keluarkan dari build: `Assets/Scenes/SampleScene.unity` (masih aktif di [EditorBuildSettings.asset](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/ProjectSettings/EditorBuildSettings.asset#L11-L13)) dan `Assets/Joystick Pack/Documentaion.pdf`.
* Evaluasi ulang paket yang tidak digunakan di [manifest.json](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Packages/manifest.json) (seperti `com.unity.ai.navigation`, `com.unity.visualscripting`, `com.unity.timeline`, `com.unity.probuilder` jika tidak dipakai runtime, serta modul seperti `xr`, `vehicles`).

#### 1.8 Cache `Shader.PropertyToID`
* **Lokasi:** [ParkourLevel.Visuals.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.Visuals.cs#L33-L36), [ParkourLevel.Visuals.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.Visuals.cs#L174-L208)
* Gunakan `static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");` dsb. alih-alih string literal, terutama sebelum shader dianimasikan di `Update()`.

---

## 2. Clean Architecture & Full-Control

### Temuan Utama

#### 2.1 Dekomposisi *God Class* `ParkourLevel`
* **Lokasi:** [ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs) (428 baris) + [ParkourLevel.Visuals.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.Visuals.cs) (211 baris)
* **Masalah:** Satu komponen bertanggung jawab atas: material factory, pencahayaan & skybox, partikel, kota prosedural, dekorasi atap, rintangan gameplay, player spawning, minimap camera, EventSystem, HUD, ownership aset, dan deteksi touchscreen tiap frame.
* **Solusi:** Pecah menjadi modul terfokus:
  * `ParkourConfig` (`ScriptableObject`) — menyimpan parameter level, warna tema, kecepatan platform/sweeper, gravitasi, jarak kabut.
  * `AtmosphereBuilder` / `MaterialLibrary` — manajemen material, skybox, partikel, dan disposisi aset.
  * `LevelDecorator` / `SkylineGenerator` — membangun elemen visual statis (atau pindahkan ke Editor script agar dapat dilihat sebelum Play!).
  * `GameBootstrap` — wiring dependency antara `Player`, `ParkourRun`, `ParkourHud`, dan `Minimap`.

#### 2.2 Hapus String Lookup & Validasi Array
* `coin.transform.Find("MinimapIcon")` ([ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L204)) rawan `NullReferenceException` jika nama child di prefab berubah. Ganti dengan referensi serialisasi di komponen prefab (mis. `CoinView` / field pada `ScoreCollectible`).
* `rooftops[0]..rooftops[3]` dan `names[index]` ([ParkourLevel.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourLevel.cs#L53-L66)) tidak memiliki validasi panjang array (`Debug.Assert` / guard clause).

#### 2.3 Hilangkan Scene-Wide Scan & Tight Coupling
* `PlayerScore.Awake()` memanggil `FindObjectsByType<ScoreCollectible>()` ([PlayerScore.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/PlayerScore.cs#L23)). Lebih bersih jika `TotalCollectibles` diinjeksi langsung oleh bootstrap (`score.Initialize(coins.Length)`).
* `ParkourRun` langsung memanipulasi `Animator`, `ParticleSystem`, `Light`, dan `ParkourHud`. Gunakan **C# events** (mis. `OnRunStateChanged`, `OnPortalUnlocked`, `OnNoticeRequested`, `OnTimeUpdated`) agar visual/UI terpisah dari logika permainan.

#### 2.4 Konsistensi Namespace & Konvensi Penamaan
* `SafeAreaHandler` berada di `namespace MobileUIDemo` ([SafeAreaHandler.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/SafeAreaHandler.cs#L4)), sementara 13 skrip lainnya di global namespace. Satukan di bawah namespace proyek (mis. `SkyscraperParkour`).
* `PlayerController.cs` memakai PascalCase untuk field `[SerializeField] private` (`WalkSpeed`, `JumpForce`), sedangkan skrip lain memakai camelCase (`degreesPerSecond`, `points`).
* `MovingPlatform.cs` mengekspos `public` field (`pointA`, `pointB`, `speed`, `waitTime`); ubah ke `[SerializeField] private` dengan property read-only jika perlu.

---

## 3. Pixel-Perfect & Zero-Latency UX

### Temuan Utama

#### 3.1 Skala UI & Ketajaman Ikon Radar
* **Lokasi:** [ParkourHud.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourHud.cs#L39-L41), [ParkourHud.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourHud.cs#L65), [ParkourHud.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourHud.cs#L244-L259)
* `matchWidthOrHeight = 0f` (100% mengikuti lebar) membuat HUD terlalu besar di layar 4:3/tablet atau terlalu kecil di layar ultrawide. Ubah ke `0.5f` (balanced) atau hitung rasio aspek secara adaptif.
* `CreateCircle()` menghasilkan tekstur **96×96 px**, tetapi dipakai untuk bingkai Radar berukuran **158×158 px** (upscale ~1.65×), menyebabkan tepi radar terlihat buram di monitor resolusi tinggi. Naikkan ke **256×256 px** atau gunakan shader SDF lingkaran (tajam di segala resolusi).
* **Radar Player Marker** hanya berupa titik merah statis; tambahkan panah/kerucut arah (*forward cone*) atau penanda utara agar pemain langsung paham orientasi ruang.

#### 3.2 Penanganan Input Pause (`Esc`) & Sensitivitas Sentuh
* **Lokasi:** [PlayerController.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/PlayerController.cs#L159-L171), [ParkourRun.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourRun.cs#L39-L49), [ParkourTouchLook.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourTouchLook.cs#L18)
* Tombol `Esc` hanya diproses di `PlayerController.UpdateDesktopLook()`, yang **berhenti berjalan saat modal Bantuan terbuka** (`!AcceptsInput`). Akibatnya pemain tidak bisa menekan `Esc` untuk menutup jendela bantuan.
* `ParkourTouchLook` menormalkan `data.delta` terhadap tinggi `1080f`, tetapi belum ada pengaturan sensitivitas untuk pemain (desktop maupun mobile).
* `SafeAreaHandler.Update()` memeriksa `Screen.safeArea` setiap frame; bisa tetap ringan, tetapi pastikan tidak memicu layout rebuild berulang.

#### 3.3 `Physics.SyncTransforms()` & Jitter Platform Bergerak
* **Lokasi:** [MovingPlatform.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/MovingPlatform.cs#L43-L44)
* `Physics.SyncTransforms()` menyinkronkan **seluruh transform kotor di physics world** setiap frame saat platform bergerak. Saat proyek berkembang (banyak objek dinamis), ini dapat menurunkan frame time.
* Pastikan pergerakan platform & player tidak menghasilkan micro-jitter pada monitor 144Hz+.

#### 3.4 Game Feel, Feedback Visual & Audio
* Belum ada **Audio Feedback** sama sekali (lompat, mendarat, bounce, koin, checkpoint, gerbang terbuka, hazard, menang). Audio sangat menentukan persepsi *zero-latency*.
* Belum ada transisi halus saat respawn (fade/vignette flash singkat) atau notifikasi toast (fade in/out).
* Tombol UI gelap (`Ink`) tidak memiliki *hover/pressed highlight* yang kontras, sehingga terasa kaku saat diklik dengan mouse.
* Tambahkan **FOV Kick** tipis saat *sprint* atau *bounce* untuk meningkatkan sensasi kecepatan.

---

## 4. Deterministic & Single-Responsibility Code

### Temuan Utama

#### 4.1 Ketidaksinkronan Loop `Update()` vs `FixedUpdate()`
* **Lokasi:** [MovingPlatform.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/MovingPlatform.cs#L22), [ParkourSweeper.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourSweeper.cs#L14), [PlayerController.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/PlayerController.cs#L57)
* **Masalah:**
  * `MovingPlatform` bergerak di `Update()` menggunakan `Time.deltaTime`.
  * `ParkourSweeper` berputar di `FixedUpdate()` menggunakan `Time.fixedDeltaTime`.
  * `PlayerController` bergerak di `Update()` menggunakan `Time.deltaTime`.
* **Dampak:** Pada framerate berbeda (30 vs 60 vs 144 FPS), fase relatif antara palang berputar, platform bergerak, dan posisi pemain bisa bergeser (tidak deterministik). Selain itu, integrasi Euler sederhana di `PlayerController.HandleMovement()` membuat tinggi lompatan sedikit berbeda saat terjadi lonjakan `deltaTime`.
* **Solusi:** Clamp `float step = Mathf.Min(Time.deltaTime, 0.05f);` dan gunakan integrasi **velocity-Verlet / midpoint** untuk gerak vertikal (`verticalSpeed`), serta pertimbangkan satu timeline deterministik untuk rintangan (`elapsed` atau `FixedUpdate()` terpadu).

#### 4.2 Pencampuran `Time.time`, `Time.deltaTime`, dan `Time.unscaledTime`
* `CoinRotation.cs` ([CoinRotation.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/CoinRotation.cs#L28)) memakai `Time.time` untuk efek mengambang; lebih baik menggunakan akumulator lokal atau `elapsed` agar mudah di-reset/disinkronkan.
* `ParkourRun.cs` ([ParkourRun.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourRun.cs#L67)) memakai `Time.unscaledTime` untuk masa berlaku toast notifikasi, sehingga saat pemain membuka panel Bantuan (pause) selama beberapa detik, pesan tetap menghilang.

#### 4.3 Pelanggaran SRP pada `ParkourTrigger`, `PlayerScore`, dan `ParkourRun`
* [ParkourTrigger.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourTrigger.cs): Satu kelas menampung 6 peran berbeda (`Checkpoint`, `Bounce`, `Hazard`, `Fall`, `PortalApproach`, `Portal`) beserta animasi squash-and-stretch bounce pad. Akibatnya setiap trigger membawa properti mati (`PadTop`, `Spawn`, `CheckpointNumber`).
  * **Rekomendasi:** Pecah menjadi `CheckpointTrigger`, `BouncePad`, `HazardTrigger`, `PortalGateTrigger`.
* [PlayerScore.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/PlayerScore.cs): Menggabungkan model skor, pencarian koin, formatting UI, dan pemanggilan `SceneManager.LoadScene` (`RestartLevel()`).
* [ParkourRun.cs](file:///d:/Rizky/Kuliah%20ITS/SEMESTER%205/Grafika%20Komputer%20-%20D/fp-parkour-grafkom/Assets/Scripts/ParkourRun.cs): Menggabungkan timer, checkpoint, pause, cursor lock, toast queue, portal VFX/animasi, dan layar menang.

---

## 5. Potensi Improvisasi Khusus Mata Kuliah Grafika Komputer

Karena ini adalah **Final Project Grafika Komputer**, poin penilaian tertinggi biasanya berasal dari **implementasi konsep rendering, shader, geometri, pencahayaan, dan optimasi grafis yang terukur**:

| Fitur Grafika Komputer | Implementasi yang Disarankan | Nilai Akademik / Visual |
| :--- | :--- | :--- |
| **Custom HLSL Shaders** | 1. **Portal Vortex / Energy Shader** (UV distortion + Fresnel + animated plasma noise).<br>2. **Procedural Window Facade Shader** untuk menara skyline (grid jendela menyala/mati deterministik per gedung tanpa tekstur berat).<br>3. **Coin Rim / Hologram Shader** (Fresnel glow + specular sheen).<br>4. **Soft Particles** pada `ParkourParticles.shader` dengan `_CameraDepthTexture`. | Sangat tinggi — langsung mendemonstrasikan pipeline programmable vertex/fragment shader. |
| **Procedural Mesh Generation** | Bangun lengkungan portal, pagar, atau pita lintasan dengan kode mesh prosedural (vertex, normal, UV, triangle indices) dibandingkan `CreatePrimitive`. | Membuktikan pemahaman struktur data mesh 3D & normal calculation. |
| **Lighting & Post-Processing** | Tambahkan URP Volume Profile khusus (`SkyscraperParkourProfile`) dengan **ACES Tonemapping**, **Selective Bloom** (hanya emissive & portal), **Color Grading**, dan opsi **Day / Sunset / Cyberpunk Night** mode. | Meningkatkan kualitas visual secara drastis dan menunjukkan kontrol HDR pipeline. |
| **Camera & Projection Tech** | Tambahkan efek **FOV kick** saat sprint/bounce, transisi kamera intro singkat saat mulai level, atau *toggle* mode **Wireframe / Normal Buffer / Debug View** untuk demonstrasi saat presentasi dosen. | Nilai tambah luar biasa saat demo tugas akhir grafkom! |
| **Culling & Profiling Terukur** | Dokumentasikan perbandingan **Before vs After** dari Unity Profiler & Frame Debugger (Draw Calls, Batches, SetPass Calls, Triangles, Frame Time ms, GC Alloc/frame). | Memberikan bukti kuantitatif prinsip *End-to-End Precision*. |

---

## 6. Roadmap Eksekusi yang Direkomendasikan

### P0 — Quick Wins (Dampak Besar, Risiko Rendah)
1. Hilangkan GC allocation per frame di `ParkourRun.Update()` / `ParkourHud.UpdateTime()` (update hanya saat detik berubah + `SetText`).
2. Matikan `RequireDepthTexture`, `RequireOpaqueTexture`, dan `AdditionalLightShadows` yang tidak dipakai di `PC_RPAsset.asset`; set `m_GenerateMips: 0` di `MinimapRT.renderTexture`.
3. Perbaiki ownership `ParkourHud` (`IDisposable`) dan restore `RenderSettings.skybox` di `ParkourLevel.OnDestroy()`.
4. Nonaktifkan `radarCamera` saat `paused`/`finished`, ubah `CanvasScaler.matchWidthOrHeight` ke `0.5f`, dan tingkatkan resolusi sprite lingkaran ke `256×256` (atau SDF shader).
5. Clamp `Time.deltaTime` + integrasi velocity-Verlet di `PlayerController.cs` dan perbaiki tombol `Esc` untuk menutup modal Bantuan.

### P1 — Peningkatan Kualitas Grafika Komputer (Nilai Jual Utama)
1. Buat **Portal Energy Shader** (HLSL) + **Procedural Skyscraper Window Shader** (HLSL) + upgrade `ParkourParticles.shader`.
2. Konfigurasi URP Post-Processing Volume (ACES Tonemapping + Bloom + Color Adjustments).
3. Tambahkan penanda arah pemain di radar, audio SFX ringan, transisi fade saat respawn, dan mode visual/debug view untuk presentasi.
4. Kompres `Concrete042A_1K-PNG_NormalGL.png` & bersihkan scene/aset/package tak terpakai.

### P2 — Refactoring Arsitektur Bersih
1. Pecah `ParkourLevel` menjadi `ParkourConfig` (`ScriptableObject`), `LevelBuilder`, dan `MaterialLibrary` (atau pindah generasi statis ke Editor menu agar scene langsung terlihat di Edit Mode).
2. Pecah `ParkourTrigger` menjadi komponen single-responsibility terpisah.
3. Ganti `coin.transform.Find("MinimapIcon")` dengan serialized field dan hapus `FindObjectsByType<ScoreCollectible>()` di `PlayerScore`.
4. Samakan namespace & coding convention di seluruh skrip.

---

> **Catatan Verifikasi:** Seluruh temuan di atas didasarkan pada pembacaan langsung kode sumber, shader, render texture, texture importer `.meta`, `PC_RPAsset.asset`, `Mobile_RPAsset.asset`, `EditorBuildSettings.asset`, dan `Packages/manifest.json`. Untuk metrik performa aktual (FPS, draw calls, VRAM, GC bytes/frame), lakukan *capture* di **Unity Profiler** dan **Frame Debugger** pada scene `SkyscraperParkour.unity` sebelum dan sesudah optimasi.
