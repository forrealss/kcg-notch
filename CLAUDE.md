# KCG Notch

Satu repo dan satu kode tampilan untuk Windows (WPF, `src/Lekuk.App`) dan Linux (kode yang sama di atas Avalonia, `src/Lekuk.App.Linux`). Logika bersama ada di `src/Lekuk.Core`. Arsitektur dan keputusan ada di `PLANNING.md`.

## Wajib: catat perbedaan Windows dan Linux

Setiap kali fitur atau perilaku di Windows ditambah, diubah, atau dihapus, pakai skill `sinkron-linux` sebelum pekerjaannya dianggap selesai: bawa ke Linux, atau catat di `LINUX.md` bahwa Linux belum sama. Jangan menunggu diminta.

## Perintah

- Bangun semuanya: `dotnet build Lekuk.slnx`
- Tes: `dotnet test tests/Lekuk.Tests` dan `dotnet test tests/Lekuk.Linux.Tests`
- Paket Linux: `sh installer/linux/buat.sh`
- Lihat tampilan Linux tanpa Linux: `LEKUK_FOTO=<nama> dotnet run --project tests/Lekuk.Linux.Gambar -- <folder>`
