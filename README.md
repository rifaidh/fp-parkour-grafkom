# Skyscraper Parkour 3D

**Pilih Bahasa / Choose Language:**  
[Bahasa Indonesia](#bahasa-indonesia) · [English](#english)

---

## Daftar Isi / Table of Contents

- [Bahasa Indonesia](#bahasa-indonesia)
  - [Menjalankan proyek](#menjalankan-proyek)
  - [Kontrol](#kontrol)
  - [Rute dan Level](#rute-dan-level)
  - [Fitur & Mekanik Terbaru](#fitur--mekanik-terbaru)
  - [Sistem Koin & Rating Bintang](#sistem-koin--rating-bintang)
  - [Struktur proyek](#struktur-proyek)
  - [Referensi aset dan kontribusi AI](#referensi-aset-dan-kontribusi-ai)
- [English](#english)
  - [Running the Project](#running-the-project)
  - [Controls](#controls)
  - [Route and Levels](#route-and-levels)
  - [Latest Features & Mechanics](#latest-features--mechanics)
  - [Coin Collection & Star Rating System](#coin-collection--star-rating-system)
  - [Project Structure](#project-structure)
  - [Asset References and AI Contribution](#asset-references-and-ai-contribution)

---

# Bahasa Indonesia

Game parkour **first-person & third-person** berbasis Unity URP dengan lintasan rooftop pencakar langit. Awalnya dirancang dengan empat rooftop dan empat koin (setiap koin bernilai 100 poin), kini diperluas menjadi **5 level bertingkat** dengan variasi rintangan *Ninja Warrior*, karakter *explorer* terartikulasi, shader HLSL kustom, dan sistem rating **0–3 bintang**.

### Menjalankan proyek

1. Buka folder `fps-tutorials-base` / `fp-parkour-grafkom` dari Unity Hub dengan Unity **6000.6.10f1** (atau versi lebih baru yang kompatibel).
2. Buka `Assets/Scenes/SkyscraperParkour.unity`, lalu tekan **Play**. Scene ini berada di urutan pertama pada daftar scene build.
3. Untuk Android, tambahkan Android Build Support, SDK, NDK, dan OpenJDK untuk versi Unity tersebut dari Unity Hub. Pilih profil Android lewat **File > Build Profiles**. Game menggunakan orientasi landscape.

### Kontrol

| Aksi | Desktop | Android |
| --- | --- | --- |
| Bergerak | WASD | Fixed Joystick di kiri |
| Lari | Shift | — |
| Lompat | Spasi | Tombol Lompat |
| Sliding | C atau Left Ctrl | Tombol Slide |
| Kamera 1P / 3P | V atau tombol `1P` / `3P` | Tombol `1P` / `3P` |
| Kamera (Look) | Klik kanan untuk mengunci kursor, arahkan mouse, Esc untuk melepas | Geser sisi kanan layar |
| Bantuan & Pilih Level | H atau tombol `?` | Tombol `?` |
| Mulai ulang | R atau tombol `Restart` | Tombol `Restart` |

### Rute dan Level

| Rooftop (Rute Dasar) | Tantangan |
| --- | --- |
| 01 Mulai | Lintasan lari terbuka, balok keseimbangan, dan *jump kicker* sebelum melompat ke rooftop 02. |
| 02 Palang | Lewati palang berputar (sisi atap tertutup dinding), lalu naiki platform bergerak ke rooftop berikutnya. |
| 03 Bounce | Hindari piston geser selebar atap, lalu injak bounce pad sambil bergerak maju. |
| 04 Portal | Ambil koin terakhir dan lewati portal finish setelah gerbang terangkat. |

**Progresi 5 Level:**
- **LV 01 · PAGI BETONAN** — Pengenalan lari, lompat, vault, *hang bar*, pendulum, dan bounce pad.
- **LV 02 · MENARA BAJA** — Kombinasi *slide gantry*, palang berputar, dan ritme platform lebih cepat.
- **LV 03 · SENJA TEMBAGA** — Pencahayaan senja, jalur bersudut, piston geser, dan bounce beruntun.
- **LV 04 · LANGIT KELABU** — Jalur zig-zag cepat, *twin sweepers*, dan tantangan kombinasi.
- **LV 05 · CAKRAWALA AKHIR** — Ujian puncak menggabungkan seluruh mekanik parkour.

**Aturan obstacle:** setiap rooftop hanya memiliki **satu** obstacle utama, setiap celah antar-rooftop hanya punya **satu** cara menyeberang (*moving platform*; *batu loncatan* hanya dipakai di celah pendek tanpa platform), dan obstacle menutup seluruh lebar rooftop (lewat dinding/rangka di sisi kiri-kanan) sehingga tidak bisa dihindari lewat pinggir. Obstacle per rooftop diatur di `ParkourLevel.cs` (`BuildProceduralLevel`) dan pada data level hasil *bake* di scene / `Resources/ParkourLayouts`.

**Variasi level:** Level 2 menekankan teknik gerak (hurdle → palang berputar → terowongan slide 4,4 m), sedangkan Level 3 menekankan timing (palang berputar berlawanan arah → pendulum → piston). Atap juga dihiasi (sambungan membran, tambalan, pipa, panel listrik, kondensor AC, skylight, dan rumah tangga di atap start).

Checkpoint berada di rooftop tengah/akhir (tidak pernah di atap dengan palang berputar). **Jatuh dari gedung ke awan** mengembalikan pemain ke checkpoint terakhir tanpa menghapus koin dan waktu. Terkena obstacle (*sweeper*, *pendulum*, *piston*) hanya memberikan dorongan *knockback* & *stagger* (tidak mereset level). Tombol `Restart` mengulang level dari awal. Di radar bulat, titik merah + panah menunjukkan posisi & arah pemain, dan titik kuning menunjukkan koin yang masih tersedia.

### Fitur & Mekanik Terbaru

- **Kamera First-Person (`1P`) & Third-Person (`3P`)**: Transisi halus dengan `SphereCast` anti-tembus dinding; pilihan mode tersimpan otomatis lintas restart dan level berikutnya.
- **Gerakan Manusia Natural**: Mode `3P` memisahkan arah kamera dan arah hadap tubuh sehingga karakter menoleh mengikuti arah lari (`A`/`D`/`S`/`W`), dilengkapi *turn banking* dan animasi prosedural penuh (*idle, run, jump rise/fall, landing, slide, speed-vault, overhead bar hang*).
- **Karakter Explorer Heroine**: Desain bergaya *Lara Croft* dengan *tank top* teal, *hot pants* denim, sabuk & strap kulit, tas punggung petualang, *hiking boots*, serta **kunciran rambut 2 segmen dinamis**.
- **Sliding Terkontrol**: Durasi singkat (`0.36s`), momentum halus, *cooldown* (`0.28s`), dan kembali otomatis ke *running* (tidak dapat dieksploitasi dengan menahan tombol).
- **Variasi Obstacle**: *Hurdle Vault*, *Slide Gantry*, *Rotating Sweeper*, *Swinging Pendulum*, *Piston Bumper*, *Balance Beam*, *Stepping Pylons*, *Jump Kicker*, *Moving Platform*, dan *Bounce Pad* (*Monkey Bar Hang* tidak lagi dipakai di level).
- **Environment & Shader HLSL**: `PortalEnergy.shader` (vortex portal prosedural), `SkyscraperWindow.shader` (jendela gedung prosedural GPU-instanced), `ParkourParticles.shader` (dengan fog URP), dua lapis skyline *parallax*, burung mengepak, drone, kipas AC berputar, dan *aviation beacon*.

### Sistem Koin & Rating Bintang

Rating bintang dihitung otomatis saat mencapai **Portal Finish** berdasarkan **persentase aktual koin yang dikumpulkan** dibanding total koin pada level tersebut:

| Bintang | Persentase Koin |
| :---: | --- |
| 0 Bintang | `0%` |
| 1 Bintang | `1% – 49%` |
| 2 Bintang | `50% – 79%` |
| 3 Bintang | `80% – 100%` |

Layar hasil menampilkan level yang diselesaikan, total koin (`X / Y`), persentase, skor, waktu, dan animasi kemunculan bintang bertahap.

### Struktur proyek

- Empat atap dan empat koin awal disimpan sebagai instance prefab di scene (`Assets/Scenes/SkyscraperParkour.unity`). Tata letak keduanya bisa disunting dari Hierarchy. `ParkourLevel` (bersama `ParkourLevel.Visuals.cs` dan `ParkourLevelData.cs`) memasang properti, rintangan, pencahayaan, efek partikel, shader, dan HUD ketika Play dimulai.
- `PlayerController` menangani gerak, kamera `1P`/`3P`, lompat (*variable jump height* + *velocity-Verlet*), *slide*, *vault*, *hang bar*, *knockback*, animasi prosedural, dan perpindahan bersama `MovingPlatform`. `ParkourTouchLook` membaca geser dari sisi kanan layar.
- `ScoreCollectible` dan `PlayerScore` merekam pengambilan koin, persentase, dan perhitungan rating `0–3` bintang. `ParkourRun` mengatur timer, checkpoint, bantuan, progresi level, dan kondisi selesai.
- `AmbientWorldMotion` menggerakkan kipas AC, lampu beacon, drone, burung, ayunan pendulum, dan piston geser secara *zero-GC*.
- `FinishGate.controller` menggunakan parameter `Open` untuk menjalankan klip `FinishGateOpen.anim`. Klip menggeser daun gerbang ke atas ketika pemain mendekati portal finish.
- `MinimapFollow` mengarahkan kamera ortografis mengikuti posisi dan arah pemain. Hasilnya ditampilkan melalui `MinimapRT` dan masker bulat pada HUD Safe Area.

### Referensi aset dan kontribusi AI

- Prefab bangunan dan model `Assets/Models/Coin.fbx` berasal dari aset yang sudah ada di proyek. Sumber asli dan lisensi model koin masih perlu dikonfirmasi untuk laporan akhir.
- Tekstur atap menggunakan *Concrete 042 A*. [ambientCG Concrete 042 A](https://ambientcg.com/view?id=Concrete042A)
- Tekstur fasad lokal bernama `Facade022C_1K-PNG`. [Katalog fasad ambientCG](https://ambientcg.com/list?q=facade)
- Kontrol sentuh memakai *Joystick Pack* dari Fenerax Studios. [Unity Asset Store](https://assetstore.unity.com/packages/tools/input-management/joystick-pack-107631)
- Asisten AI membantu mengimplementasikan tata letak level, mekanik parkour, HUD, efek partikel, shader HLSL, dan material koin. Skor, gerak pemain, dan platform dikembangkan dari skrip proyek yang sudah ada.

---

# English

A **first-person & third-person** Unity URP rooftop parkour game. Originally built with four rooftops and four coins (each worth 100 points), it now expands into **5 progressive levels** featuring *Ninja Warrior*–style obstacles, an articulated *explorer* runner avatar, custom HLSL shaders, and an automatic **0–3 star** rating system.

### Running the Project

1. Open the `fps-tutorials-base` / `fp-parkour-grafkom` folder from Unity Hub with Unity **6000.6.10f1** (or a compatible newer version).
2. Open `Assets/Scenes/SkyscraperParkour.unity` and press **Play**. This scene is first in the build scene list.
3. For Android, install Android Build Support, SDK, NDK, and OpenJDK for that Unity version in Unity Hub. Select the Android profile via **File > Build Profiles**. The game runs in landscape orientation.

### Controls

| Action | Desktop | Android |
| --- | --- | --- |
| Move | WASD | Left Fixed Joystick |
| Sprint | Shift | — |
| Jump | Space | Jump Button |
| Slide | C or Left Ctrl | Slide Button |
| Camera 1P / 3P | V or `1P` / `3P` button | `1P` / `3P` button |
| Look Around | Right-click to lock cursor, move mouse, Esc to release | Swipe right side of screen |
| Help & Level Select | H or `?` button | `?` button |
| Restart | R or `Restart` button | `Restart` button |

### Route and Levels

| Rooftop (Base Route) | Challenge |
| --- | --- |
| 01 Start | Open sprint runway, balance beam, and side jump kicker leading to Rooftop 02. |
| 02 Sweeper | Clear the spinning sweeper (roof sides are walled off), then ride the moving platform to the next rooftop. |
| 03 Bounce | Dodge the roof-wide sliding piston, then hit the bounce pad moving forward. |
| 04 Portal | Grab the final coins and cross the finish portal as the gate lifts. |

**5-Level Progression:**
- **LV 01 · PAGI BETONAN** — Introduction to running, jumping, vaulting, hang bars, pendulums, and bounce pads.
- **LV 02 · MENARA BAJA** — Introduces slide gantries, faster sweepers, and tighter platform rhythms.
- **LV 03 · SENJA TEMBAGA** — Warm dusk lighting, angled crossings, sliding pistons, and consecutive bounces.
- **LV 04 · LANGIT KELABU** — Fast zig-zag route, twin sweepers, and advanced obstacle combos.
- **LV 05 · CAKRAWALA AKHIR** — Final gauntlet combining every parkour mechanic.

**Obstacle rules:** each rooftop has exactly **one** main obstacle, each gap between rooftops has exactly **one** way across (the *moving platform*; *stepping pylons* only appear on short gaps without a platform), and every obstacle spans the full rooftop width (via side walls / frames) so it cannot be dodged along the edges. Per-roof obstacles are configured in `ParkourLevel.cs` (`BuildProceduralLevel`) and in the baked level data in the scene / `Resources/ParkourLayouts`.

**Level variety:** Level 2 focuses on movement technique (hurdle → spinning sweeper → 4.4 m slide tunnel) while Level 3 focuses on timing (counter-rotating sweeper → pendulum → piston). Rooftops are also dressed up (membrane seams, patches, pipes, electrical panel, AC condenser, skylight, and a stairwell bulkhead on the start roof).

Checkpoints are placed on safe rooftops (never on rooftops with spinning sweepers). **Falling off a building into the clouds** returns the player to the last checkpoint without losing collected coins or elapsed time. Hitting obstacles (*sweeper*, *pendulum*, *piston*) applies **physical knockback & stagger** instead of resetting the level. On the circular radar, the red dot + arrow indicates the player's position and heading, while yellow dots show remaining coins.

### Latest Features & Mechanics

- **First-Person (`1P`) & Third-Person (`3P`) Camera**: Smooth world-space blending with wall-avoiding `SphereCast` pullback; camera preference persists across restarts and all subsequent levels.
- **Natural Human Movement**: In `3P` mode, camera yaw and character facing yaw are decoupled so the runner naturally turns toward travel direction (`A`/`D`/`S`/`W`), with dynamic turn banking and full procedural animation (*idle, run, jump rise/fall, landing, slide, speed-vault, overhead bar hang*).
- **Explorer Heroine Avatar**: *Lara Croft*–inspired design with a teal athletic tank top, denim hot pants, leather belt & thigh straps, explorer backpack, hiking boots, and a **2-segment physics-animated ponytail**.
- **Controlled Sliding**: Short, crisp slide duration (`0.36s`), smooth eased momentum, `0.28s` cooldown, and automatic stand-up recovery (holding the key cannot extend slide indefinitely).
- **Rich Obstacle Variety**: *Hurdle Vault*, *Slide Gantry*, *Rotating Sweeper*, *Swinging Pendulum*, *Piston Bumper*, *Balance Beam*, *Stepping Pylons*, *Jump Kicker*, *Moving Platform*, and *Bounce Pad* (*Monkey Bar Hang* is no longer used in levels).
- **Living Environment & Custom HLSL Shaders**: `PortalEnergy.shader` (procedural vortex portal), `SkyscraperWindow.shader` (GPU-instanced procedural skyscraper facades), `ParkourParticles.shader` (with URP fog), dual-layer parallax skyline, flapping bird flocks, patrolling drones, spinning AC fans, and pulsing aviation beacons.

### Coin Collection & Star Rating System

Stars are awarded automatically upon reaching the **Finish Portal**, calculated from the **actual percentage of coins collected** out of the active level's total coins:

| Stars | Coin Percentage |
| :---: | --- |
| 0 Stars | `0%` |
| 1 Star | `1% – 49%` |
| 2 Stars | `50% – 79%` |
| 3 Stars | `80% – 100%` |

The finish screen displays the completed level, collected vs. total coins (`X / Y`), percentage, score, elapsed time, and staggered animated star reveals.

### Project Structure

- The initial four rooftops and four coins are stored as prefab instances in `Assets/Scenes/SkyscraperParkour.unity` and can be edited in the Hierarchy. `ParkourLevel` (with `ParkourLevel.Visuals.cs` and `ParkourLevelData.cs`) builds props, obstacles, lighting, particles, shaders, and HUD on Play.
- `PlayerController` manages movement, `1P`/`3P` camera, jumping (*variable jump height* + *velocity-Verlet*), sliding, vaulting, hang-bar traversal, knockback, procedural animation, and `MovingPlatform` riding. `ParkourTouchLook` reads right-side touch swipes.
- `ScoreCollectible` and `PlayerScore` track coins, percentage, and `0–3` star ratings. `ParkourRun` handles the timer, checkpoints, help modal, level switching, and finish flow.
- `AmbientWorldMotion` drives AC fans, aviation beacons, drones, birds, swinging pendulums, and sliding pistons with zero GC allocation.
- `FinishGate.controller` uses the `Open` parameter to play `FinishGateOpen.anim`, lifting the gate when approaching the finish portal.
- `MinimapFollow` aligns the orthographic radar camera with the player's position and yaw, rendered into `MinimapRT` inside the Safe Area circular mask.

### Asset References and AI Contribution

- Building prefabs and `Assets/Models/Coin.fbx` come from pre-existing project assets. The original source and license of the coin model should still be confirmed for the final report.
- Rooftop texture uses *Concrete 042 A*. [ambientCG Concrete 042 A](https://ambientcg.com/view?id=Concrete042A)
- Local facade texture is named `Facade022C_1K-PNG`. [ambientCG facade catalog](https://ambientcg.com/list?q=facade)
- Touch controls use *Joystick Pack* by Fenerax Studios. [Unity Asset Store](https://assetstore.unity.com/packages/tools/input-management/joystick-pack-107631)
- AI assistants helped implement level layouts, parkour mechanics, HUD, particle effects, custom HLSL shaders, and coin materials. Scoring, player movement, and moving platforms evolved from existing project scripts.
