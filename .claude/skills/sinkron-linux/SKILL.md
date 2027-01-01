---
name: sinkron-linux
description: Menjaga KCG Notch versi Linux mengikuti versi Windows. Pakai setiap kali fitur, perilaku, pengaturan, atau perbaikan di src/Lekuk.App, src/Lekuk.Windows, atau src/Lekuk.Core ditambah, diubah, atau dihapus; sebelum merilis versi baru; dan saat pengguna bertanya apa yang belum sama di Linux atau meminta fitur Windows dibawa ke Linux.
---

# Sinkron Linux

`LINUX.md` adalah satu-satunya catatan resmi kesetaraan Windows dan Linux. Fitur Windows boleh selesai lebih dulu, tetapi tidak boleh ada yang tertinggal tanpa tercatat.

## Setelah mengubah versi Windows

1. Lihat apa saja yang berubah sejak catatan terakhir, termasuk yang belum di-commit:

   ```sh
   git log --oneline "$(git log -1 --format=%H -- LINUX.md)..HEAD" -- src/Lekuk.App src/Lekuk.Windows src/Lekuk.Core
   git status --short -- src
   ```

2. Untuk setiap perubahan yang terasa oleh pengguna, pilih salah satu:
   - **Bawa sekarang**. Kode `src/Lekuk.App` juga dikompilasi untuk Linux, jadi perubahan tampilan biasanya sudah ikut; tinggal dibangun dan dilihat.
   - **Catat** bila belum bisa dibawa: tambahkan baris di "Perubahan Windows yang belum dibawa ke Linux" berisi versi, perubahannya, dan yang perlu dibuat di Linux.
   - **Tidak berlaku** bila memang khusus Windows. Tulis alasannya.

   Refaktor yang tidak terasa oleh pengguna tidak perlu dicatat.
3. Perbarui status fiturnya di tabel. Halaman, widget, atau pintasan baru wajib punya baris sendiri; `LinuxParityTests` gagal bila tidak ada.
4. Sampaikan ke pengguna, singkat: apa yang sudah sama, dan apa yang dicatat belum.

## Membawa fitur ke Linux

1. Bangun: `dotnet build src/Lekuk.App.Linux`. Kesalahan di sini berarti ada yang belum punya padanan:
   - API baru di `Lekuk.Windows`: tulis versi Linux-nya di `Lekuk.Linux` dengan nama dan bentuk yang sama.
   - Nama WPF yang belum dikenal: tambahkan di `Lekuk.App.Linux/Wpf`. Gaya XAML yang tidak bisa diterjemahkan: tulis di `Lekuk.App.Linux/Gaya`.
   - Ikon baru: tambahkan kodenya di `Lekuk.App.Linux/Huruf/buat.py`, lalu jalankan skripnya.
2. Tulisan yang hanya benar di Windows: beri versi Linux di `Khusus/Kata.json`. Pengaturan yang tidak ada artinya di Linux: tambahkan di `Khusus/Words.cs` dan catat alasannya di `LINUX.md`.
3. Lihat hasilnya: `LEKUK_FOTO=hal-05 dotnet run --project tests/Lekuk.Linux.Gambar -- <folder>` menggambar tampilan yang namanya cocok; `periksa` dan `dock-periksa` menjalankan pemeriksaan mandiri. Bandingkan dengan `KcgNotch.exe --snapshot <folder>` di Windows.

Aturannya:

- Logika bersama ditaruh di `Lekuk.Core`, bukan disalin.
- Jangan memindahkan API Windows ke `Core`, dan jangan mengubah perilaku versi Windows tanpa diminta.
- Tambahkan tes di `tests/Lekuk.Linux.Tests`.
- Rahasia seperti API key hanya lewat Secret Service, tidak pernah ke berkas biasa.
- Sesudahnya, hapus barisnya dari daftar yang belum dibawa dan perbarui statusnya.

Status **Sama** hanya untuk fitur yang sudah dicoba di desktop Linux sungguhan. Lulus tes atau CI saja berarti **Sebagian**, dengan catatan "Belum dicoba di desktop asli."

## Sebelum rilis

1. Kerjakan langkah di atas sampai tidak ada perubahan yang belum tercatat.
2. Ubah baris `Terakhir diperiksa untuk versi X.Y.Z` menjadi versi yang akan dirilis. `installer/rilis.ps1` menolak merilis bila angkanya berbeda. Jangan mengganti angkanya tanpa benar-benar memeriksa.
3. Rilis Linux dibuat GitHub sendiri begitu tag `linux-vX.Y.Z-beta.N` di-push, setelah semua pemeriksaan lulus (`.github/workflows/rilis-linux.yml`). Perbarui dulu `installer/linux/catatan-rilis.md`. Push tag hanya bila pengguna meminta rilis.
4. Rilis Linux selalu prerelease. Jangan pernah menjadikannya "Latest", karena versi Windows mencari pembaruan di sana.
