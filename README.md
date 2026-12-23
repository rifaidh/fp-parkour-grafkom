# Skyscraper Parkour 3D

Skyscraper Parkour 3D adalah game parkour untuk proyek akhir Grafika Komputer yang dibuat dengan Unity dan Universal Render Pipeline (URP). Pemain berlari di atas gedung pencakar langit, melompati celah antaratap, dan melewati rintangan untuk mencapai portal finis. Kamu bisa bermain dari sudut pandang orang pertama atau ketiga.

## Menjalankan game di Unity Editor

Siapkan **Unity Hub**, **Unity Editor 6000.6.10f1**, Git, dan Git LFS. Proyek ini menggunakan **URP 17.6.0** dan Git LFS untuk menyimpan aset seperti tekstur dan model 3D.

1. Jika belum memiliki salinan proyek, jalankan perintah berikut di terminal.

   ```sh
   git lfs install
   git clone https://github.com/rifaidh/fp-parkour-grafkom.git
   cd fp-parkour-grafkom
   git lfs pull
   ```

2. Di Unity Hub, buka **Projects > Add > Add project from disk**. Pilih folder `fp-parkour-grafkom` yang berisi `Assets`, `Packages`, dan `ProjectSettings`.
3. Buka proyek dengan Unity **6000.6.10f1**. Tunggu hingga Unity selesai mengunduh paket dan mengimpor aset.
4. Di panel **Project**, buka `Assets/Scenes/SkyscraperParkour.unity`, lalu tekan **Play**. Ketiga level menggunakan scene yang sama. Tekan **H** untuk memilih level.

Jika tekstur atau model hilang setelah proses kloning, jalankan `git lfs pull` dari folder proyek, lalu biarkan Unity mengimpor ulang aset.

### Build dan menjalankan di Windows

1. Buka **File > Build Profiles**, pilih profil Windows (64-bit), lalu aktifkan profil tersebut jika diperlukan.
2. Pastikan scene `SkyscraperParkour` tercantum dan aktif dalam **Scene List**.
3. Klik **Build** dan pilih folder keluaran, misalnya `Build`. Jalankan `Skyscraper Parkour 3D.exe` setelah build selesai. Simpan executable bersama folder data dan file pendukung hasil build.

Proyek menggunakan `PC_RPAsset.asset` untuk kualitas PC dan `Mobile_RPAsset.asset` untuk kualitas Mobile. Build terakhir pada Windows 64-bit berhasil dengan 0 error dan 0 warning.

### Menjalankan di Android

1. Di Unity Hub, tambahkan modul **Android Build Support** beserta **Android SDK & NDK Tools** dan **OpenJDK** ke instalasi Unity yang digunakan.
2. Di Unity Editor, buka **File > Build Profiles**, tambahkan atau pilih profil **Android**, lalu aktifkan dengan **Switch Profile** jika perlu.
3. Pastikan `SkyscraperParkour` dicentang di **Scene List**. Hubungkan perangkat Android dengan **USB debugging** aktif, pilih perangkat tersebut di **Run Device**, lalu klik **Build And Run**.

## Cara bermain

Ikuti lintasan menuju portal finis sambil mengumpulkan koin. Pada radar, titik merah menunjukkan posisimu dan titik kuning menunjukkan koin. Jika terjatuh, kamu kembali ke checkpoint terakhir atau ke titik awal jika belum mencapai checkpoint.

| Level | Tantangan |
| --- | --- |
| 1 · Pagi Betonan | Pelajari jarak lompatan antaratap dan cari jalur untuk mengumpulkan koin. |
| 2 · Menara Baja | Sesuaikan waktu lompatan dengan gerakan palang dan platform yang lebih cepat. |
| 3 · Senja Tembaga | Lewati dua kenaikan ketinggian dengan memanfaatkan pantulan beruntun. |

Saat mencapai portal, kamu bisa melihat waktu tempuh, jumlah koin, dan perolehan bintang. **Target tiga bintang adalah minimal 80% koin di level tersebut.** Kamu mendapat dua bintang jika mengumpulkan 50% hingga kurang dari 80%, satu bintang jika mengambil setidaknya satu koin tetapi kurang dari 50%, dan nol bintang jika tidak mengambil koin.

## Kontrol

| Aksi | PC |
| --- | --- |
| Bergerak | W, A, S, D |
| Mengarahkan kamera | Gerakkan mouse |
| Berlari | Tahan Shift sambil bergerak |
| Melompat | Spasi |
| Meluncur di bawah rintangan | C atau Ctrl kiri |
| Beralih antara kamera orang pertama dan ketiga | V |
| Membuka atau menutup bantuan dan pilihan level | H |
| Mengulang level saat ini | R |

Di **Android**, gunakan joystick kiri untuk bergerak, usap sisi kanan layar untuk mengarahkan kamera, lalu gunakan tombol **Lompat** dan **Slide** untuk melewati rintangan.

## Struktur level dan pengeditan

Ketiga level tersedia sebagai layout di Hierarchy pada scene `SkyscraperParkour`. Saat permainan dimulai atau level berganti, skrip `ParkourLevel` mengaktifkan layout yang sesuai, memuat prefab gedung latar, awan, dan pemain, serta menerapkan tema pencahayaan dan kabut.

- `Assets/Prefabs/ParkourCourses/` berisi prefab lintasan Level 1–3.
- `Assets/Prefabs/ParkourScenery/` berisi prefab gedung latar dan lautan awan setiap level.
- `Assets/Prefabs/ParkourPlayer/` berisi prefab pemain.

Untuk mengedit lintasan, buka scene utama dan pilih **Parkour > Edit Level 1**, **Edit Level 2**, atau **Edit Level 3**. Untuk perubahan pada gedung latar dan awan, edit dan simpan prefab terkait di folder `ParkourScenery`.

## Referensi aset dan kontribusi AI

- Prefab bangunan berasal dari aset yang sudah ada di proyek.
- Model koin (`Assets/Models/Coin.fbx`) menggunakan [Coin karya Quaternius](https://poly.pizza/m/7IrL01B97W) dari Poly Pizza.
- Tekstur atap menggunakan *Concrete 042 A*. [ambientCG Concrete 042 A](https://ambientcg.com/view?id=Concrete042A)
- Tekstur fasad lokal bernama `Facade022C_1K-PNG`. [Katalog fasad ambientCG](https://ambientcg.com/list?q=facade)
- Kontrol sentuh memakai *Joystick Pack* dari Fenerax Studios. [Unity Asset Store](https://assetstore.unity.com/packages/tools/input-management/joystick-pack-107631)

AI membantu mengatur alur permainan, mulai dari menentukan layout level yang diaktifkan saat permainan dimulai hingga menangani transisi ke level berikutnya. AI juga membantu membuat objek karakter, menambahkan detail pada objek, serta mengembangkan mekanik parkour, tampilan informasi saat bermain (HUD), efek partikel, dan shader HLSL.
