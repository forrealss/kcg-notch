**Versi percobaan untuk Linux.** Belum lengkap seperti versi Windows, dan baru diuji otomatis di Ubuntu dengan layar tiruan. Masukan dari desktop asli sangat membantu.

Pengguna Windows: ini bukan untuk Anda, tetap pakai [rilis Windows terbaru](https://github.com/hanzhighmekaniq/Lekuk/releases/latest).

## Pasang

Butuh Linux 64-bit (x86-64) dengan X11, atau Wayland dengan XWayland. Tidak perlu .NET dan tidak perlu `sudo`.

```sh
sha256sum -c HanzDeck-@VERSI@-linux-x64.tar.gz.sha256
tar -xzf HanzDeck-@VERSI@-linux-x64.tar.gz
cd HanzDeck-@VERSI@-linux-x64
./pasang.sh
~/.local/bin/hanzdeck
```

Tambahkan `--mulai-otomatis` pada `./pasang.sh` supaya terbuka saat masuk. Untuk menutup, klik kanan pada notch. Untuk mencopot, jalankan `./copot.sh`.

Bila tidak mau terbuka di Debian atau Ubuntu, pasang dulu pustakanya: `sudo apt install libice6 libsm6 libfontconfig1`. Paket ICU (`libicu`) juga harus ada; biasanya sudah terpasang.

## Yang sudah ada

- Notch di tengah atas, terbuka saat ditunjuk, dan bisa disematkan
- Halaman Musik untuk pemutar yang mendukung MPRIS, misalnya Spotify, VLC, dan browser
- Halaman Sistem: CPU, RAM, suhu, dan baterai

Yang belum ada dicatat di [LINUX.md](https://github.com/hanzhighmekaniq/Lekuk/blob/@TAG@/LINUX.md).

## Tolong dicoba

1. Notch menempel di tepi atas dan tetap di depan jendela lain, termasuk panel atas GNOME atau KDE
2. Area kosong di kiri dan kanan notch tetap bisa diklik
3. Notch tidak merebut fokus saat sedang mengetik
4. Judul, sampul, jeda, dan geser posisi lagu di pemutar yang biasa dipakai
5. Tampilan saat ada aplikasi layar penuh, dua monitor, atau skala layar selain 100%

[**Laporkan di sini**](https://github.com/hanzhighmekaniq/Lekuk/issues/new?title=Linux%3A%20&body=Distro%20dan%20versi%3A%0ADesktop%20%28GNOME%2FKDE%2Flainnya%29%3A%0AX11%20atau%20Wayland%20%28echo%20%24XDG_SESSION_TYPE%29%3A%0ASkala%20layar%20dan%20jumlah%20monitor%3A%0A%0AYang%20terjadi%3A%0A%0AYang%20diharapkan%3A%0A%0AIsi%20~%2F.local%2Fshare%2Fhanzdeck%2Fgalat.txt%20bila%20ada%3A%0A). Sertakan tangkapan layar bila bisa.
