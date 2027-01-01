# KCG Notch: asisten pribadi di desktop

KCG Notch menempatkan asisten pribadi di tepi atas layar. Jadwal, tugas, musik, pencarian, AI, dan kontrol perangkat bisa dibuka dari satu tempat, tanpa berpindah aplikasi.

| | |
| --- | --- |
| Versi terbaru | 1.7.0 (1 Januari 2027) |
| Windows | Windows 11, atau Windows 10 versi 2004 ke atas, 64-bit |
| Linux | Masih beta, 64-bit, X11 atau Wayland dengan XWayland |
| Bahasa | Indonesia, Inggris, Melayu, Spanyol, Rusia |
| Unduh | [Rilis terbaru](https://github.com/forrealss/kcg-notch/releases/latest) |

Sebelumnya bernama **HanzDeck**. Di kode, proyek ini masih memakai nama pertamanya, **Lekuk**.

## Tujuan

- **Mengurangi pindah aplikasi.** Hal kecil yang sering dicek, seperti jadwal, cuaca, lagu, dan baterai, cukup dilihat di notch.
- **Mencatat secepat mengetik kalimat.** Tugas dan pengingat ditulis dengan bahasa sehari-hari, tanpa mengisi formulir.
- **Membuat desktop rapi dan enak dilihat.** Notch, Dock, bar atas, dan widget memakai satu gaya yang sama.
- **Menjaga data tetap milik pengguna.** Data disimpan di komputer sendiri, tanpa akun KCG Notch dan tanpa server.
- **Membuka semua fitur.** Tidak ada versi Pro atau fitur yang dikunci.

## Fitur unggulan

### 1. Notch

Bentuk kecil di tepi atas layar yang melebar saat ditunjuk atau diklik. Isinya 22 halaman yang bisa diurutkan atau dimatikan. Saat tertutup, notch tetap bisa menampilkan hal penting seperti lagu, timer, dan status AI.

### 2. Spotlight

Satu kolom cari di tengah layar, seperti di macOS. Hasilnya baru turun setelah mengetik.

- Mencari aplikasi, berkas, folder, pengaturan Windows, dan web.
- Menampilkan semua aplikasi menurut kategori, lewat ikon kisi di kanan atau panah bawah. Tombol X mengembalikannya.
- Menghitung dan menjalankan perintah langsung, misalnya `25*48`, `timer 10 menit`, atau `tugas belanja besok jam 10`.
- Dibuka dengan `Alt+Spasi`. Tombol Windows juga bisa dipakai setelah dinyalakan di Pengaturan, bagian **Tangkapan dan pencarian**.

### 3. Asisten harian

- **Tugas dan pengingat** dari kalimat biasa, misalnya `rapat besok jam 10 sampai 11` atau `setiap senin dan kamis`.
- **Kalender** bulan dan pekan, termasuk langganan iCal dari Google Calendar atau Outlook (hanya baca).
- **Catatan**, **timer**, **Pomodoro**, dan **stopwatch**.
- **Keuangan** untuk mencatat uang masuk dan keluar.
- **Jadwal salat**, **cuaca**, dan **pengingat minum**.

### 4. AI

- **Tanya AI** dengan Claude, OpenAI, Gemini, atau OpenRouter.
- **Terjemahan** lewat penyedia AI yang sama.
- **Status Claude Code** di notch: sedang bekerja, menunggu izin, atau sudah selesai.

Tanya AI dan Terjemahan memakai API key milik pengguna sendiri. Biayanya mengikuti penyedia yang dipilih.

### 5. Musik dan lirik

Mengontrol lagu dari pemutar yang sedang berjalan dan menampilkan lirik yang mengikuti lagu. Lirik bisa melayang di desktop, dikunci, atau dibuat layar penuh, dengan latar transparan atau mengikuti warna lagu.

### 6. Dock, bar atas, dan widget

- **Dock** dengan pembesaran ikon, grup, dan aplikasi yang disematkan.
- **Bar atas** berisi status perangkat, termasuk panel CPU, RAM, GPU, suhu, dan kipas.
- **Tombol Menu Mulai** di Dock dan bar atas, yang membuka Spotlight.
- **Stage Manager** untuk merapikan jendela yang terbuka.
- **17 jenis widget** desktop, misalnya jam, kalender, cuaca, tugas, dan musik.

Semuanya opsional. Taskbar Windows bisa disembunyikan dan kembali saat KCG Notch ditutup.

### 7. Alat cepat

- **Pusat Kontrol** untuk volume, kecerahan, Wi-Fi, Bluetooth, dan hotspot.
- **Tangkapan layar** dan **baca teks dari layar**.
- **Rak berkas** dan **riwayat salinan**.
- **Prompter**, **layar siaga**, **wallpaper**, dan **pratinjau berkas** dengan tombol Spasi.

## Pintasan utama

Semuanya bisa diubah di Pengaturan.

| Pintasan di Windows | Fungsi |
| --- | --- |
| `Alt+Spasi` | Membuka Spotlight |
| `Ctrl+Alt+N` | Menyematkan notch supaya tetap terbuka |
| `Ctrl+Alt+Spasi` | Tanya AI |
| `Ctrl+Shift+A` | Tangkapan layar |
| `Ctrl+Shift+2` | Membaca teks dari layar |
| `Ctrl+Alt+K` | Mengunci atau membuka kunci lirik |

Di Linux, Spotlight dibuka dengan `Ctrl+Alt+F`.

## Cara memasang

### Windows

1. Buka [rilis terbaru](https://github.com/forrealss/kcg-notch/releases/latest) dan unduh `KcgNotch-1.7.0-setup.exe`. Angkanya mengikuti versi terbaru.
2. Klik dua kali berkasnya.
3. Bila muncul "Windows protected your PC", klik **More info**, lalu **Run anyway**. Peringatan ini muncul karena KCG Notch belum punya tanda tangan digital.
4. Pilih bahasa, lalu klik **Pasang**.
5. Ikuti perkenalan singkat saat KCG Notch pertama kali terbuka.

Tidak perlu hak administrator atau aplikasi tambahan.

**Pembaruan:** KCG Notch memeriksa versi baru sekali sehari dan menawarkannya sendiri.

**Menghapus:** buka Pengaturan Windows > Aplikasi > KCG Notch > Hapus instalan. Anda akan ditanya apakah datanya ikut dihapus.

### Linux (beta)

1. Buka [daftar rilis](https://github.com/forrealss/kcg-notch/releases), lalu unduh berkas `.tar.gz` dan `.sha256` dari rilis Linux terbaru.
2. Jalankan perintah ini di folder unduhan, tanpa `sudo`:

   ```sh
   sha256sum -c KcgNotch-1.7.0-linux-x64.tar.gz.sha256
   tar -xzf KcgNotch-1.7.0-linux-x64.tar.gz
   cd KcgNotch-1.7.0-linux-x64
   ./pasang.sh
   ~/.local/bin/kcgnotch
   ```

**Menghapus:** jalankan `./copot.sh` dari folder yang sama. Data pengguna tidak ikut dihapus.

Beberapa fitur butuh paket tambahan. Daftarnya ada di halaman rilis Linux.

### Dari kode sumber

Butuh Git dan .NET SDK 10.0.400 atau yang lebih baru di versi 10.0.

```sh
git clone https://github.com/forrealss/kcg-notch.git
cd kcg-notch
dotnet build Lekuk.slnx
dotnet test tests/Lekuk.Tests
```

Di Windows, klik dua kali `jalankan.cmd` untuk membangun dan membuka aplikasinya.

## Langkah pertama setelah terpasang

1. Tunjuk notch di tepi atas layar untuk membukanya.
2. Tekan `Alt+Spasi`, lalu ketik `tugas belanja besok jam 10`.
3. Di Pengaturan, nyalakan Dock, bar atas, atau widget bila ingin memakainya.
4. Untuk memakai Tanya AI, buka halamannya dan masukkan API key.

## Data dan privasi

Tugas, catatan, keuangan, dan pengaturan disimpan di `%LOCALAPPDATA%\Lekuk` (Windows) atau `~/.local/share/hanzdeck` (Linux). Cadangan dibuat sekali sehari dan 14 yang terakhir disimpan.

API key disimpan di Windows Credential Manager, atau GNOME Keyring dan KWallet di Linux. API key tidak ikut dicadangkan.

KCG Notch memakai internet hanya untuk fitur berikut:

| Fitur | Layanan | Yang dikirim |
| --- | --- | --- |
| Cuaca | Open-Meteo | Nama kota yang dicari dan koordinatnya |
| Lirik | LRCLIB | Judul, artis, album, dan durasi lagu |
| Tanya AI dan Terjemahan | Penyedia AI yang dipilih | Teks yang ditanyakan atau diterjemahkan |
| Kurs | ExchangeRate-API | Permintaan kurs saja |
| Langganan kalender | Alamat iCal dari pengguna | Permintaan kalender saja |
| Pembaruan | GitHub | Permintaan versi terbaru |
| Cari di web | Google, dibuka di peramban | Kata yang dicari, setelah pilihannya diklik |

## Teknologi

| Bagian | Yang dipakai |
| --- | --- |
| Bahasa dan runtime | C# dan .NET 10 |
| Tampilan Windows | WPF |
| Tampilan Linux | Kode tampilan yang sama, dijalankan di atas Avalonia |
| Data | SQLite dan JSON |
| Pemasang Windows | Inno Setup |

Versi 1.7.0 lulus 812 tes logika bersama dan 27 tes Linux; satu tes Linux dilewati.

## Batasan saat ini

- **Linux belum dicoba di desktop asli**, baru diuji otomatis dengan layar tiruan. Perbedaannya dengan Windows ada di [LINUX.md](LINUX.md).
- **Pemasang Windows belum ditandatangani**, jadi peringatan SmartScreen masih bisa muncul.
- **Google Calendar dan Outlook hanya bisa dibaca** lewat tautan iCal. Acara tidak bisa diubah dari KCG Notch.
- **Status AI coding hanya untuk Claude Code.** Alat lain belum didukung.

Keputusan teknis dan riwayat pengembangannya ada di [PLANNING.md](PLANNING.md).
