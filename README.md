# Skyscraper Parkour 3D

Game parkour first-person Unity URP dengan empat rooftop. Tujuannya mengumpulkan empat koin, lalu melewati portal di rooftop tertinggi. Setiap koin bernilai 100 poin.

## Menjalankan proyek

1. Buka folder `fps-tutorials-base` dari Unity Hub dengan Unity **6000.6.10f1**.
2. Buka `Assets/Scenes/SkyscraperParkour.unity`, lalu tekan **Play**. Scene ini berada di urutan pertama pada daftar scene build.
3. Untuk Android, tambahkan Android Build Support, SDK, NDK, dan OpenJDK untuk versi Unity tersebut dari Unity Hub. Pilih profil Android lewat **File > Build Profiles**. Game menggunakan orientasi landscape.

| Aksi | Desktop | Android |
| --- | --- | --- |
| Bergerak | WASD | Fixed Joystick di kiri |
| Lari | Shift | — |
| Lompat | Spasi | Tombol Lompat |
| Kamera | Klik kanan untuk mengunci kursor, arahkan mouse, Esc untuk melepas | Geser sisi kanan layar |
| Bantuan | H atau tombol ? | Tombol ? |
| Mulai ulang | R atau tombol Restart | Tombol Restart |

## Rute

| Rooftop | Tantangan |
| --- | --- |
| 01 Mulai | Ambil koin pertama dan lompat ke rooftop 02. |
| 02 Palang | Lewati palang berputar, ambil koin, lalu tunggu platform di ujung atap. |
| 03 Bounce | Turun dari platform, ambil koin ketiga, lalu injak bounce pad sambil bergerak maju. |
| 04 Portal | Ambil koin terakhir dan lewati portal setelah gerbang terangkat. |

Checkpoint berada di rooftop 02 dan 03. Jatuh atau terkena palang mengembalikan pemain ke checkpoint terakhir tanpa menghapus koin dan waktu. Tombol Restart mengulang level dari awal. Di radar bulat, titik merah menunjukkan posisi pemain dan titik kuning menunjukkan koin yang masih tersedia.

## Struktur proyek

- Empat atap dan empat koin disimpan sebagai instance prefab di scene. Tata letak keduanya bisa disunting dari Hierarchy. `ParkourLevel` memasang properti, rintangan, pencahayaan, efek partikel, dan HUD ketika Play dimulai.
- `PlayerController` menangani gerak, kamera, lompat, dan perpindahan bersama `MovingPlatform`. `ParkourTouchLook` membaca geser dari sisi kanan layar.
- `ScoreCollectible` dan `PlayerScore` merekam pengambilan koin. `ParkourRun` mengatur timer, checkpoint, bantuan, dan kondisi menang.
- `FinishGate.controller` menggunakan parameter `Open` untuk menjalankan klip `FinishGateOpen.anim`. Klip menggeser daun gerbang ke atas. Gerbang dan aura diaktifkan ketika skor kolektibel mencapai 4/4.
- `MinimapFollow` mengarahkan kamera ortografis mengikuti posisi dan arah pemain. Hasilnya ditampilkan melalui `MinimapRT` dan masker bulat pada HUD Safe Area.

## Referensi aset dan kontribusi AI

- Prefab bangunan dan model `Assets/Models/Coin.fbx` berasal dari aset yang sudah ada di proyek. Sumber asli dan lisensi model koin masih perlu dikonfirmasi untuk laporan akhir.
- Tekstur atap menggunakan *Concrete 042 A*. [ambientCG Concrete 042 A](https://ambientcg.com/view?id=Concrete042A)
- Tekstur fasad lokal bernama `Facade022C_1K-PNG`. [Katalog fasad ambientCG](https://ambientcg.com/list?q=facade)
- Kontrol sentuh memakai *Joystick Pack* dari Fenerax Studios. [Unity Asset Store](https://assetstore.unity.com/packages/tools/input-management/joystick-pack-107631)
- Asisten AI membantu mengimplementasikan tata letak level, mekanik parkour, HUD, efek partikel, dan material koin. Skor, gerak pemain, dan platform dikembangkan dari skrip proyek yang sudah ada.
