<div align="center">

<img src="src/Lekuk.App.Linux/Aset/kcgnotch.png" width="96" alt="Logo KCG Notch">

# KCG Notch

Asisten pribadi di tepi atas layar, untuk Windows dan Linux.

**[Unduh untuk Windows](https://github.com/forrealss/kcg-notch/releases/latest)** · [Semua rilis, termasuk Linux](https://github.com/forrealss/kcg-notch/releases) · [Ringkasan lengkap](SUMMARY-PERSONAL-ASSISTANT.md)

<img src="docs/gambar/spotlight.png" width="760" alt="Spotlight menambahkan tugas belanja untuk besok jam 10">

</div>

KCG Notch menyatukan jadwal, tugas, musik, pencarian, AI, dan kontrol perangkat di satu tempat, jadi Anda tidak perlu berpindah aplikasi. Semua fiturnya terbuka, dan data Anda disimpan di komputer sendiri.

Sebelumnya bernama HanzDeck.

## Fitur

- **Notch** dengan 22 halaman yang terbuka saat ditunjuk, dan bisa diurutkan atau dimatikan.
- **Spotlight**, kolom cari di tengah layar untuk aplikasi, berkas, pengaturan, dan web.
- **Perintah dengan kalimat biasa**, misalnya `tugas belanja besok jam 10` atau `timer 10 menit`.
- **Asisten harian**: kalender, tugas, pengingat, catatan, keuangan, cuaca, dan jadwal salat.
- **Tanya AI dan terjemahan** dengan API key Anda sendiri untuk Claude, OpenAI, Gemini, atau OpenRouter.
- **Musik dan lirik** yang mengikuti lagu, bisa melayang di desktop atau layar penuh.
- **Dock, bar atas, Stage Manager, dan 17 jenis widget**, semuanya opsional.

| | |
| --- | --- |
| ![Halaman Beranda](docs/gambar/beranda.png) | ![Halaman Musik dengan lirik](docs/gambar/musik.png) |
| ![Pusat Kontrol](docs/gambar/pusat-kontrol.png) | ![Halaman Kalender](docs/gambar/kalender.png) |

![Dock KCG Notch](docs/gambar/dock.png)

Gambar di atas memakai data contoh dan tampilan berbahasa Inggris. Bahasa Indonesia, Melayu, Spanyol, dan Rusia juga tersedia.

## Memasang di Windows

Butuh Windows 11, atau Windows 10 versi 2004 ke atas, 64-bit.

1. Buka [rilis terbaru](https://github.com/forrealss/kcg-notch/releases/latest), lalu unduh berkas `KcgNotch-...-setup.exe`.
2. Klik dua kali berkasnya. Bila muncul "Windows protected your PC", klik **More info**, lalu **Run anyway**. Peringatan ini muncul karena pemasangnya belum punya tanda tangan digital.
3. Pilih bahasa, lalu klik **Pasang**.

Tidak perlu hak administrator. Versi baru ditawarkan otomatis. Pengguna HanzDeck cukup menerima pembaruannya; data dan pengaturannya tetap terpakai.

## Memasang di Linux (beta)

Butuh Linux 64-bit dengan X11, atau Wayland dengan XWayland. Unduh `KcgNotch-...-linux-x64.tar.gz` dari [daftar rilis](https://github.com/forrealss/kcg-notch/releases), buka arsipnya, lalu jalankan `./pasang.sh` tanpa `sudo`. Di GNOME, keluar dari sesi lalu masuk lagi sesudahnya, supaya bar atas bisa menggantikan panel bawaannya.

Versi ini baru diuji otomatis dengan layar tiruan, belum di desktop Linux asli. Perbedaannya dengan Windows ada di [LINUX.md](LINUX.md).

## Mulai memakai

| Pintasan di Windows | Fungsi |
| --- | --- |
| `Alt+Spasi` | Membuka Spotlight |
| `Ctrl+Alt+N` | Menyematkan notch supaya tetap terbuka |
| `Ctrl+Alt+Spasi` | Tanya AI |
| `Ctrl+Shift+A` | Tangkapan layar |

Di Linux, Spotlight dibuka dengan `Ctrl+Alt+F`. Semua pintasan bisa diubah di Pengaturan.

## Membangun dari kode

Butuh .NET SDK 10.0.400 atau yang lebih baru di versi 10.0.

```sh
git clone https://github.com/forrealss/kcg-notch.git
cd kcg-notch
dotnet build Lekuk.slnx
dotnet test tests/Lekuk.Tests
```

Di Windows, klik dua kali `jalankan.cmd` untuk membangun dan membuka aplikasinya. Nama proyek di kode masih **Lekuk**, nama pertamanya.

## Dokumen

- [Ringkasan lengkap](SUMMARY-PERSONAL-ASSISTANT.md): tujuan, semua fitur, privasi, dan batasannya
- [PLANNING.md](PLANNING.md): arsitektur dan riwayat keputusan
- [LINUX.md](LINUX.md): yang sudah dan belum sama di Linux
- [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt): komponen pihak ketiga dan lisensinya
