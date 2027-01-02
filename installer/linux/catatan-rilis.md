**Versi percobaan untuk Linux.** Sekarang tampilan dan fiturnya mengikuti versi Windows: semua halaman, Pengaturan, Pusat Kontrol, widget, Dock, bar atas, dan pembaruan otomatis. Beberapa hal tetap berbeda karena diatur desktop Linux, dan ditulis di bawah. Baru diuji otomatis di Ubuntu dengan layar tiruan, belum di desktop asli, jadi masukan sangat membantu.

**HanzDeck sekarang bernama KCG Notch.** Data, pengaturan, dan API key tetap terpakai. HanzDeck yang sudah terpasang dipindahkan otomatis, lalu dibuka dengan perintah `kcgnotch`. Di halaman ini, unduh berkas yang namanya diawali `KcgNotch`; yang diawali `HanzDeck` isinya sama dan hanya untuk pembaruan otomatis.

Tombol Menu Mulai di Dock dan bar atas kini membuka Spotlight.

**Di GNOME, bar atas bisa menggantikan panel bawaannya.** Setelah memasang, keluar dari sesi lalu masuk lagi, dan nyalakan bar atas di Pengaturan. Panel aslinya tetap muncul saat tombol Super ditekan.

Pengguna Windows: ini bukan untuk Anda, tetap pakai [rilis Windows terbaru](https://github.com/forrealss/kcg-notch/releases/latest).

## Pasang

Butuh Linux 64-bit (x86-64) dengan X11, atau Wayland dengan XWayland. Tidak perlu .NET dan tidak perlu `sudo`. Bila beta sebelumnya masih terbuka, tutup dulu.

```sh
sha256sum -c KcgNotch-@VERSI@-linux-x64.tar.gz.sha256
tar -xzf KcgNotch-@VERSI@-linux-x64.tar.gz
cd KcgNotch-@VERSI@-linux-x64
./pasang.sh
~/.local/bin/kcgnotch
```

Setelah itu KCG Notch ada di menu aplikasi. Mulai otomatis dinyalakan dari Pengaturan, bagian Umum. Untuk menutup, pakai ikon tray, atau jalankan `~/.local/bin/kcgnotch --tutup`. Untuk mencopot, jalankan `./copot.sh`; catatan dan pengaturan Anda tidak ikut dihapus.

Bila tidak mau terbuka di Debian atau Ubuntu: `sudo apt install libice6 libsm6 libfontconfig1`.

## Agar semua fitur jalan

Semuanya opsional. Tanpa program ini, KCG Notch tetap jalan dan hanya fitur itu yang tidak aktif.

| Fitur | Paket di Debian atau Ubuntu |
| --- | --- |
| Volume dan pilihan speaker | `pulseaudio-utils` |
| Wi-Fi dan hotspot | `network-manager` |
| Baca teks dari layar | `tesseract-ocr`, ditambah `tesseract-ocr-ind` untuk bahasa Indonesia |
| Pratinjau PDF | `poppler-utils` |
| Putar berkas suara | `mpv` atau `ffmpeg` |
| Ucapan | `espeak-ng` |
| API key untuk Tanya AI dan Terjemahan | GNOME Keyring atau KWallet, biasanya sudah ada |

## Yang memang berbeda dari Windows

- Di GNOME dan desktop lain yang panelnya di atas, notch menempel tepat di bawah panel itu, bukan di tepi layar. Di GNOME 45 sampai 51, panelnya digantikan selama bar atas menyala; ini bisa dimatikan di Pengaturan, bagian Bar atas
- Spotlight, kolom cari di tengah layar, dibuka dengan Ctrl+Alt+F. Tombol Super dan Alt+Spasi tetap milik desktopnya
- Selain panel atas GNOME, panel atau taskbar bawaan desktop tidak bisa disembunyikan, dan menu aplikasi lain tidak tampil di bar atas
- Di Wayland, pintasan global, daftar jendela, dan Dock hanya melihat aplikasi X11. Paling lengkap di sesi X11
- Di Wayland, tombol Buka kunci pada lirik melayang bisa tidak muncul. Kuncinya tetap bisa dibuka dari halaman Musik di notch atau Pengaturan
- Ikon tray di GNOME butuh ekstensi AppIndicator, yang sudah ada di Ubuntu

Daftar lengkapnya di [LINUX.md](https://github.com/forrealss/kcg-notch/blob/@TAG@/LINUX.md).

## Tolong dicoba

1. Notch menempel di tepi atas atau tepat di bawah panel desktop, tetap di depan jendela lain, dan tidak merebut fokus saat mengetik
2. Area kosong di kiri dan kanan notch tetap bisa diklik
3. Lagu di pemutar yang biasa dipakai: judul, sampul, jeda, lirik
4. Volume, kecerahan, Wi-Fi, dan Bluetooth di Pusat Kontrol
5. Dock, bar atas, dan widget dari Pengaturan. Di GNOME: bar atas menggantikan panel bawaannya, dan panel itu kembali setelah KCG Notch ditutup
6. Pintasan, misalnya Ctrl+Alt+N dan Ctrl+Shift+A untuk tangkapan layar
7. Lirik melayang: dikunci, dibuka lagi dengan menunjuk liriknya atau Ctrl+Alt+K, dan diklik dua kali untuk layar penuh
8. Spotlight dengan Ctrl+Alt+F: langsung bisa diketik, menutup dengan Esc atau klik di luar, dan panah bawah membuka semua aplikasi
9. Layar penuh, dua monitor, atau skala layar selain 100%

[**Laporkan di sini**](https://github.com/forrealss/kcg-notch/issues/new?title=Linux%3A%20&body=Distro%20dan%20versi%3A%0ADesktop%20%28GNOME%2FKDE%2Flainnya%29%3A%0AX11%20atau%20Wayland%20%28echo%20%24XDG_SESSION_TYPE%29%3A%0ASkala%20layar%20dan%20jumlah%20monitor%3A%0A%0AYang%20terjadi%3A%0A%0AYang%20diharapkan%3A%0A%0AIsi%20~%2F.local%2Fshare%2Fkcgnotch%2Fgalat.txt%20bila%20ada%3A%0A). Sertakan tangkapan layar bila bisa.
