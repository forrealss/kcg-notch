# Kesetaraan Windows dan Linux

Daftar resmi fitur yang sudah dan belum sama. Setiap perubahan fitur di Windows wajib dicatat di sini, pada commit yang sama atau sebelum rilis. Caranya ada di `.claude/skills/sinkron-linux/SKILL.md`.

Terakhir diperiksa untuk versi 1.5.2

Status yang dipakai:

- **Sama**: perilakunya setara dan sudah dicoba di Linux.
- **Sebagian**: sudah ada, tetapi ada yang kurang atau belum dicoba. Kekurangannya ditulis di catatan.
- **Belum**: belum dibuat.
- **Tidak berlaku**: memang khusus Windows. Alasannya ditulis di catatan.

## Halaman notch

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `NotchPage.Home` | Belum |  |
| `NotchPage.Today` | Belum |  |
| `NotchPage.Control` | Belum | Perlu PipeWire, NetworkManager, dan BlueZ. |
| `NotchPage.Search` | Belum |  |
| `NotchPage.Chat` | Belum | Menunggu penyimpanan API key lewat Secret Service. |
| `NotchPage.Translate` | Belum | Menunggu penyimpanan API key lewat Secret Service. |
| `NotchPage.Music` | Sebagian | Kontrol, sampul, dan geser posisi sudah ada. Lirik, gaya kaset, dan tombol buka pemutar belum. Lulus dengan mpv di Ubuntu; pemutar lain belum dicoba. |
| `NotchPage.Timer` | Belum |  |
| `NotchPage.Tasks` | Belum |  |
| `NotchPage.Notes` | Belum |  |
| `NotchPage.Calendar` | Belum |  |
| `NotchPage.Water` | Belum |  |
| `NotchPage.Shelf` | Belum | Di Linux huruf besar dan kecil membedakan nama berkas; `FileShelf` di Core masih menyamakannya. |
| `NotchPage.Prayer` | Belum |  |
| `NotchPage.Weather` | Belum |  |
| `NotchPage.Reminders` | Belum |  |
| `NotchPage.Notifications` | Belum | Perlu pemantau notifikasi D-Bus. |
| `NotchPage.Money` | Belum |  |
| `NotchPage.Prompter` | Belum |  |
| `NotchPage.Color` | Belum |  |
| `NotchPage.Ai` | Belum |  |
| `NotchPage.System` | Sebagian | CPU, RAM, suhu, dan baterai sudah ada. GPU, kipas, dan grafik belum. |

## Widget desktop

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `WidgetKind.Overview` | Belum |  |
| `WidgetKind.Clock` | Belum |  |
| `WidgetKind.Date` | Belum |  |
| `WidgetKind.Weather` | Belum |  |
| `WidgetKind.Water` | Belum |  |
| `WidgetKind.Prayer` | Belum |  |
| `WidgetKind.Music` | Belum |  |
| `WidgetKind.Tasks` | Belum |  |
| `WidgetKind.Note` | Belum |  |
| `WidgetKind.Battery` | Belum |  |
| `WidgetKind.Gallery` | Belum |  |
| `WidgetKind.Calendar` | Belum |  |
| `WidgetKind.Timer` | Belum |  |
| `WidgetKind.System` | Belum |  |
| `WidgetKind.WorldClock` | Belum |  |
| `WidgetKind.Shortcuts` | Belum |  |
| `WidgetKind.Moon` | Belum |  |

## Pintasan global

| Fitur | Linux | Catatan |
| --- | --- | --- |
| `HotkeyAction.PinNotch` | Belum |  |
| `HotkeyAction.AskAi` | Belum |  |
| `HotkeyAction.Capture` | Belum |  |
| `HotkeyAction.CaptureFull` | Belum |  |
| `HotkeyAction.CaptureArea` | Belum |  |
| `HotkeyAction.Search` | Belum |  |
| `HotkeyAction.ControlCenter` | Belum |  |
| `HotkeyAction.Launcher` | Belum |  |
| `HotkeyAction.Shelf` | Belum |  |
| `HotkeyAction.PowerMenu` | Belum |  |
| `HotkeyAction.LockScreen` | Belum |  |
| `HotkeyAction.Prompter` | Belum |  |
| `HotkeyAction.ReadText` | Belum |  |
| `HotkeyAction.Translate` | Belum |  |
| `HotkeyAction.Today` | Belum |  |

## Bagian lain

| Fitur | Linux | Catatan |
| --- | --- | --- |
| Bentuk, tema, dan animasi notch | Sebagian | Latar kaca, butiran, dan warna sampul belum. Tanpa compositor, atau bila compositor menyala belakangan, sudutnya siku. Lulus di Ubuntu dengan layar tiruan; belum dicoba di desktop asli. |
| Buka dengan ditunjuk atau diklik, dan sematan | Sebagian | Lulus di Ubuntu dengan layar tiruan; belum dicoba di desktop asli. |
| Slot di notch tertutup | Sebagian | Jam, tanggal, baterai, CPU, RAM, dan suhu sudah ada. Tugas, air, GPU, dan cincin status belum. |
| Notch tipis, minimal, dan sembunyi saat layar penuh | Belum | |
| Menggeser notch dan mengingat halaman terakhir | Belum | Letak dari berkas pengaturan sudah diikuti. |
| Jendela Pengaturan | Belum | `settings.json` dibaca saat dibuka, tetapi belum bisa diubah dari aplikasi. |
| Peringatan, HUD, dan mata notch | Belum | |
| Status AI coding | Belum | Penerimanya sudah ada di Core. |
| Lirik melayang | Belum | |
| Tur dan sapaan | Belum | |
| Ikon tray | Belum | Tutup lewat klik kanan pada notch. |
| Dock, bilah atas, Stage, dan menu mulai | Belum | Desktop Linux sudah punya sendiri, jadi dikerjakan paling akhir. |
| Wallpaper dan mode siaga | Belum | |
| Tangkapan layar dan baca teks | Belum | |
| Cadangan data | Belum | |
| Mulai otomatis | Sebagian | Lewat `pasang.sh --mulai-otomatis`, belum dari aplikasi. |
| Pembaruan otomatis | Belum | Unduh paket baru dan jalankan `pasang.sh` lagi. |
| Layanan pembaca kipas | Tidak berlaku | Linux menyediakan sensornya lewat `/sys/class/hwmon`. |

## Perubahan Windows yang belum dibawa ke Linux

Yang terbaru di atas. Tulis versi, perubahannya, dan apa yang perlu dibuat di Linux. Hapus barisnya setelah selesai dibawa.

| Versi | Perubahan di Windows | Yang perlu dibuat di Linux |
| --- | --- | --- |
| 1.5.2 | Panel tersendiri untuk CPU, RAM, GPU, suhu, dan kipas dengan grafik satu menit | Grafik di halaman Sistem, serta bacaan GPU dan kipas |
| 1.5.2 | Klik ketiga di Dock membuka lagi jendela yang diperkecil | Menunggu Dock ada di Linux |
