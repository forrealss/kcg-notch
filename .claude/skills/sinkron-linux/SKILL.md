---
name: sinkron-linux
description: Menjaga HanzDeck versi Linux mengikuti versi Windows. Pakai setiap kali fitur, perilaku, pengaturan, atau perbaikan di src/Lekuk.App, src/Lekuk.Windows, atau src/Lekuk.Core ditambah, diubah, atau dihapus; sebelum merilis versi baru; dan saat pengguna bertanya apa yang belum sama di Linux atau meminta fitur Windows dibawa ke Linux.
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
   - **Bawa sekarang** bila logikanya sudah di `Lekuk.Core` dan tampilannya kecil.
   - **Catat** bila belum dibawa: tambahkan baris di "Perubahan Windows yang belum dibawa ke Linux" berisi versi, perubahannya, dan yang perlu dibuat di Linux.
   - **Tidak berlaku** bila memang khusus Windows. Tulis alasannya.

   Refaktor yang tidak terasa oleh pengguna tidak perlu dicatat.
3. Perbarui status fiturnya di tabel. Halaman, widget, atau pintasan baru wajib punya baris sendiri; `LinuxParityTests` gagal bila tidak ada.
4. Sampaikan ke pengguna, singkat: apa yang sudah sama, dan apa yang dicatat belum.

## Membawa fitur ke Linux

- Logika bersama ditaruh di `Lekuk.Core`, bukan disalin. Akses sistem di `Lekuk.Linux`, tampilan di `Lekuk.App.Linux`.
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
