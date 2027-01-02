# Kesetaraan Windows dan Linux

Daftar resmi fitur yang sudah dan belum sama. Setiap perubahan fitur di Windows wajib dicatat di sini, pada commit yang sama atau sebelum rilis. Caranya ada di `.claude/skills/sinkron-linux/SKILL.md`.

Terakhir diperiksa untuk versi 1.8.0

Status yang dipakai:

- **Sama**: perilakunya setara dan sudah dicoba di Linux.
- **Sebagian**: sudah ada, tetapi ada yang kurang atau belum dicoba. Kekurangannya ditulis di catatan.
- **Belum**: belum dibuat.
- **Tidak berlaku**: memang khusus Windows. Alasannya ditulis di catatan.

## Halaman notch

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `NotchPage.Home` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Today` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Control` | Sebagian | Wi-Fi dan hotspot lewat NetworkManager, Bluetooth lewat BlueZ, volume lewat `pactl`. Modul Cast tidak ada karena desktop Linux tidak punya padanan yang sama. Belum dicoba di desktop asli. |
| `NotchPage.Search` | Sebagian | Berkas dicari di folder pengguna, lebih cepat dengan `plocate`. Belum dicoba di desktop asli. |
| `NotchPage.Chat` | Sebagian | API key disimpan lewat Secret Service (GNOME Keyring atau KWallet). Belum dicoba di desktop asli. |
| `NotchPage.Translate` | Sebagian | API key disimpan lewat Secret Service (GNOME Keyring atau KWallet). Belum dicoba di desktop asli. |
| `NotchPage.Music` | Sebagian | Lewat MPRIS. Kontrolnya diuji dengan mpv di Ubuntu. Belum dicoba di desktop asli. |
| `NotchPage.Timer` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Tasks` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Notes` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Calendar` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Water` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Shelf` | Sebagian | Di Linux huruf besar dan kecil membedakan nama berkas; `FileShelf` di Core masih menyamakannya. Belum dicoba di desktop asli. |
| `NotchPage.Prayer` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Weather` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Reminders` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Notifications` | Sebagian | Notifikasi dibaca dari D-Bus sejak KCG Notch berjalan; yang datang sebelumnya tidak ikut. Menghapusnya hanya dari notch. Belum dicoba di desktop asli. |
| `NotchPage.Money` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Prompter` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.Color` | Sebagian | Kamera lewat V4L2, jadi butuh webcam yang menyediakan YUYV. Ucapan butuh `espeak-ng`. Belum dicoba di desktop asli. |
| `NotchPage.Ai` | Sebagian | Belum dicoba di desktop asli. |
| `NotchPage.System` | Sebagian | GPU AMD dari `/sys`, NVIDIA lewat `nvidia-smi`; GPU Intel tidak membuka angka bebannya. Kipas dibaca dari `/sys/class/hwmon`. Belum dicoba di desktop asli. |

## Widget desktop

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `WidgetKind.Overview` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Clock` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Date` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Weather` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Water` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Prayer` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Music` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Tasks` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Note` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Battery` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Gallery` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Calendar` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Timer` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.System` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.WorldClock` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Shortcuts` | Sebagian | Belum dicoba di desktop asli. |
| `WidgetKind.Moon` | Sebagian | Belum dicoba di desktop asli. |

## Pintasan global

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `HotkeyAction.PinNotch` | Sebagian | Di Wayland pintasan hanya terbaca saat jendela XWayland aktif. Belum dicoba di desktop asli. |
| `HotkeyAction.AskAi` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.Capture` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.CaptureFull` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.CaptureArea` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.Search` | Sebagian | Membuka Spotlight. Bawaannya Ctrl+Alt+F, karena Alt+Spasi sudah dipakai GNOME, KDE, dan lainnya. Belum dicoba di desktop asli. |
| `HotkeyAction.ControlCenter` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.Launcher` | Sebagian | Membuka Spotlight. Belum dicoba di desktop asli. |
| `HotkeyAction.Shelf` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.PowerMenu` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.LockScreen` | Sebagian | Lewat `loginctl`. Belum dicoba di desktop asli. |
| `HotkeyAction.Prompter` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.ReadText` | Sebagian | Butuh `tesseract-ocr`. Belum dicoba di desktop asli. |
| `HotkeyAction.Translate` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.Today` | Sebagian | Belum dicoba di desktop asli. |
| `HotkeyAction.LyricsLock` | Sebagian | Belum dicoba di desktop asli. |

## Bagian lain

| Fitur | Linux | Catatan |
| --- | --- | --- |
| Bentuk, tema, dan animasi notch | Sebagian | Bila desktopnya punya panel di tepi atas, seperti GNOME, notch menempel tepat di bawah panel itu, kecuali bar atas menggantikannya. Di Wayland dengan penunjuk absolut, misalnya di mesin virtual, notch bisa tetap terbuka setelah mouse pergi, karena XWayland tidak mengabarkannya; mouse biasa tidak terpengaruh. Tanpa compositor sudutnya siku. Lulus di Ubuntu dengan layar tiruan. Belum dicoba di desktop asli. |
| Buka dengan ditunjuk atau diklik, dan sematan | Sebagian | Lulus di Ubuntu dengan layar tiruan. Belum dicoba di desktop asli. |
| Slot di notch tertutup dan cincin status | Sebagian | Belum dicoba di desktop asli. |
| Notch tipis, minimal, dan sembunyi saat layar penuh | Sebagian | Di Wayland, layar penuh aplikasi Wayland tidak terbaca. Belum dicoba di desktop asli. |
| Menggeser notch dan mengingat halaman terakhir | Sebagian | Belum dicoba di desktop asli. |
| Jendela Pengaturan | Sebagian | Baris yang tidak berlaku di Linux tidak ditampilkan; daftarnya di `Khusus/Words.cs`. Warna aksen sistem memakai hijau KCG Notch. Belum dicoba di desktop asli. |
| Peringatan, HUD, dan mata notch | Sebagian | Mata tidak terpejam saat sandi diketik, karena jenis kolom di aplikasi lain tidak terbaca. Belum dicoba di desktop asli. |
| Mengganti indikator volume bawaan | Sebagian | Hanya bila desktopnya belum memegang tombol volume. GNOME dan KDE biasanya memegangnya. |
| Status AI coding | Sebagian | Butuh `/usr/bin/curl`. Belum dicoba di desktop asli. |
| Lirik dan lirik melayang | Sebagian | Tombol Buka kunci dan tombol layar penuh muncul menurut letak mouse, yang di Wayland hanya terbaca di atas jendela XWayland; kuncinya tetap bisa dibuka dari halaman Musik, Pengaturan, atau tray. Belum dicoba di desktop asli. |
| Perkenalan, tur, dan sapaan | Sebagian | Belum dicoba di desktop asli. |
| Ikon tray | Sebagian | GNOME butuh ekstensi AppIndicator (sudah ada di Ubuntu). Tanpa tray, tutup lewat `kcgnotch --tutup` atau klik kanan ikon aplikasinya. |
| Dock dan Stage | Sebagian | Animasi memperkecil jendela digambar desktopnya sendiri. Jendela aplikasi Wayland tidak terlihat. Belum dicoba di desktop asli. |
| Menyembunyikan taskbar | Tidak berlaku | Tiap desktop punya panel sendiri dan tidak ada cara umum untuk menyembunyikannya. Panel atas GNOME punya caranya sendiri, lihat "Menggantikan panel GNOME". |
| Bar atas | Sebagian | GNOME menaikkan bar setiap kali disentuh mouse, jadi notch diikat ke bar (`OverlayWindow.KeepBelow`) supaya selalu di atasnya. Di Wayland, sembunyi otomatis hanya bisa diandalkan bila panel GNOME digantikan, karena letak mouse di atas jendela Wayland tidak terbaca. Bila monitor lain berada tepat di atas layar utama, ruang kerja monitor itu rusak selama bar memesan tempat. Menu aplikasi lain (File, Edit) dan ikon tersembunyi milik aplikasi lain tidak ada. Panel Avalonia sudah memakai `Topmost`. Belum dicoba di desktop asli. |
| Menggantikan panel GNOME | Sebagian | Khusus Linux. Selama bar atas menyala, panel GNOME disembunyikan ekstensi `kcgnotch-panel`, yang dipasang `pasang.sh` dan baru aktif setelah masuk sesi lagi. Panel dan ikon tray di dalamnya tetap tampil di ringkasan Aktivitas. Ekstensinya juga mengabarkan mouse di dekat tepi atas, supaya bar yang sembunyi otomatis bisa muncul di Wayland. GNOME 45 sampai 51; lulus di GNOME 46 dan 51 tanpa layar. Di GNOME 46, area klik bar yang sembunyi otomatis terbaca terbalik: barnya tampil tetapi kliknya bisa tembus, dan saat sembunyi tempatnya masih menangkap klik. Di desktop asli (GNOME 51.2, skala 125%) panelnya sudah tergantikan; sembunyi otomatis belum dicoba di sana. |
| Tombol Menu Mulai | Sebagian | Di Dock dan bar atas, membuka Spotlight. Sematan awalnya tidak diambil dari desktop. Belum dicoba di desktop asli. |
| Spotlight | Sebagian | Tombol Super tetap milik desktopnya; buka lewat Ctrl+Alt+F, tombol Menu Mulai atau ikon cari di Dock dan bar, atau tray. Pengaturan sistem yang bisa dicari hanya yang punya padanan di desktop Linux. Belum dicoba di desktop asli. |
| Widget desktop | Sebagian | Belum dicoba di desktop asli. |
| Wallpaper | Sebagian | Satu gambar untuk semua monitor, tanpa riwayat. GNOME, KDE, Xfce, Cinnamon, dan MATE. Belum dicoba di desktop asli. |
| Layar siaga | Sebagian | Belum dicoba di desktop asli. |
| Tangkapan layar dan baca teks | Sebagian | Di Wayland lewat portal desktop, yang bisa meminta izin. Baca teks butuh `tesseract-ocr`. Belum dicoba di desktop asli. |
| Pratinjau berkas | Sebagian | Dari notch dan rak. Tombol Spasi di pengelola berkas tidak ada, karena berkas yang dipilih tidak terbaca. PDF butuh `poppler-utils`; video hanya terdengar suaranya. |
| Cadangan data | Sebagian | Belum dicoba di desktop asli. |
| Mulai otomatis | Sebagian | Lewat folder autostart, dari Pengaturan atau `pasang.sh --mulai-otomatis`. |
| Pembaruan otomatis | Sebagian | Mencari rilis beta terbaru di GitHub dan mencocokkan sidiknya. Pemasangannya belum pernah dicoba dari rilis ke rilis. |
| Layanan pembaca kipas | Tidak berlaku | Linux menyediakan sensornya lewat `/sys/class/hwmon`. |

## Perubahan Windows yang belum dibawa ke Linux

Yang terbaru di atas. Tulis versi, perubahannya, dan apa yang perlu dibuat di Linux. Hapus barisnya setelah selesai dibawa.

| Versi | Perubahan di Windows | Yang perlu dibuat di Linux |
| --- | --- | --- |
| 1.6.0 | Dropdown bar atas tetap di depan saat aplikasi yang dipin naik lagi. | Pengaturan urutan HWND khusus Windows. Uji buka ulang menu di atas aplikasi yang dipin pada X11 dan Wayland. Bila tertutup, perbaiki urutan popup Avalonia. |
| 1.6.0 | Kompilasi ulang berpemandu (`TieredPGO`) dimatikan supaya animasi pertama lebih ringan. | Ukur dulu animasi pertama di desktop Linux asli. Bila sama beratnya, matikan juga di `Lekuk.App.Linux.csproj`. |
