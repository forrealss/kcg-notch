#!/bin/sh
# Menjalankan paket yang sudah jadi di layar X11 tiruan, lalu memeriksa jendelanya.
# Butuh: xvfb, openbox, picom, dbus, x11-utils, hsetroot, xdotool, imagemagick.
# Pakai: dbus-run-session -- xvfb-run -s "-screen 0 1920x1080x24" installer/linux/uji.sh <folder program> [folder gambar]
set -eu
program=$1/hanzdeck
gambar=${2:-$(mktemp -d)}
mkdir -p "$gambar"
LEKUK_DATA=$(mktemp -d)
export LEKUK_DATA
openbox & wm=$!
sleep 1
hsetroot -solid '#4682B4'
"$program" & app=$!
trap 'kill $app ${lapis:-} $wm 2>/dev/null || true; rm -rf "$LEKUK_DATA"' EXIT

cari() {
    jendela=
    for _ in $(seq 40); do
        kill -0 $app 2>/dev/null || { echo "HanzDeck berhenti sendiri." >&2; cat "$LEKUK_DATA/galat.txt" 2>/dev/null >&2 || true; exit 1; }
        jendela=$(xdotool search --onlyvisible --name '^HanzDeck$' 2>/dev/null | head -n 1) && [ -n "$jendela" ] && break
        sleep 0.5
    done
    [ -n "$jendela" ] || { echo "Jendela tidak muncul." >&2; exit 1; }
    sleep 1
    # Pengelola jendela bisa membungkus jendelanya dengan bingkai sendiri; klik ke bingkai itu juga terhitung.
    bingkai=$(xwininfo -id "$jendela" -tree | sed -n 's/.*Parent window id: \(0x[0-9a-f]*\).*/\1/p')
}
cari
sleep 2

info=$(xprop -id "$jendela" _NET_WM_WINDOW_TYPE _NET_WM_STATE WM_CLASS)
letak=$(xwininfo -id "$jendela")
bentuk=$(xwininfo -id "$jendela" -shape)
printf '%s\n%s\n%s\n' "$info" "$letak" "$bentuk"
echo "$info" | grep -q _NET_WM_WINDOW_TYPE_DOCK
echo "$info" | grep -q _NET_WM_STATE_ABOVE
echo "$letak" | grep -Eq 'Absolute upper-left Y: +0$'

akar=$(xwininfo -root | sed -n 's/.*Window id: \(0x[0-9a-f]*\).*/\1/p')
di_notch() {
    eval "$(xdotool getmouselocation --shell)"
    echo "mouse $X,$Y di jendela $WINDOW (notch $((jendela)), bingkai $((bingkai)), akar $((akar)))"
    [ "$WINDOW" -eq "$((jendela))" ] || { [ "$((bingkai))" -ne "$((akar))" ] && [ "$WINDOW" -eq "$((bingkai))" ]; }
}
warna() { import -window root -crop "1x1+$1+$2" -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p'; }
foto() { import -window root -crop 1000x320+460+0 +repage "$gambar/$1.png"; }

gagal=0
salah() { echo "GAGAL: $1" >&2; gagal=1; }

# $1 menamai keadaannya, di gambar dan di pesan.
periksa() {
    xdotool mousemove 960 700; sleep 1
    foto "$1-tertutup"
    [ "$(warna 700 100)" = "#4682B4" ] || salah "$1: area di sekitar notch menutupi layar: $(warna 700 100)"
    # Di sebelah notch tertutup, klik harus sampai ke jendela di bawahnya.
    xdotool mousemove 600 15; sleep 0.5
    if di_notch; then salah "$1: area kosong masih menangkap mouse"; fi
    # Menunjuk notch membukanya, jadi tempat yang tadi kosong sekarang miliknya.
    xdotool mousemove 960 15; sleep 0.2; xdotool mousemove 962 16; sleep 1.5
    di_notch || salah "$1: notch tertutup tidak menangkap mouse"
    foto "$1-terbuka"
    sudut=$(warna 558 243)
    [ "$(warna 700 200)" = "#000000" ] || salah "$1: notch tidak terbuka saat ditunjuk: $(warna 700 200)"
    xdotool mousemove 700 100; sleep 0.5
    di_notch || salah "$1: notch yang terbuka tidak menangkap mouse"
    xdotool mousemove 960 700; sleep 1.5
    [ "$(warna 700 200)" = "#4682B4" ] || salah "$1: notch tidak menutup setelah ditinggalkan: $(warna 700 200)"
}

periksa tanpa-compositor
picom --backend xrender & lapis=$!
sleep 2
periksa compositor-menyusul
[ "$sudut" = "#4682B4" ] || echo "CATATAN: sudutnya siku bila compositor dinyalakan belakangan: $sudut"

# Yang biasa terjadi: compositor sudah ada sebelum HanzDeck dibuka.
kill $app; wait $app 2>/dev/null || true
"$program" & app=$!
cari
periksa dengan-compositor
[ "$sudut" = "#4682B4" ] || salah "sudut notch tidak membulat: $sudut"

LEKUK_DATA=$LEKUK_DATA timeout 10 "$program" # yang kedua harus langsung selesai
kill -0 $app
[ ! -e "$LEKUK_DATA/galat.txt" ] || { cat "$LEKUK_DATA/galat.txt" >&2; exit 1; }
[ "$gagal" -eq 0 ] || exit 1
echo "Uji paket Linux lulus."
