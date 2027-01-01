#!/bin/sh
# Menjalankan paket yang sudah jadi di layar X11 tiruan, lalu memeriksa jendela notch-nya.
# Butuh: xvfb, openbox, picom, dbus, x11-utils, hsetroot, xdotool, imagemagick.
# Pakai: dbus-run-session -- xvfb-run -s "-screen 0 1920x1080x24" installer/linux/uji.sh <folder program> [folder gambar]
set -eu
program=$1/kcgnotch
gambar=${2:-$(mktemp -d)}
mkdir -p "$gambar"
LEKUK_DATA=$(mktemp -d)
export LEKUK_DATA
openbox & wm=$!
sleep 1
hsetroot -solid '#4682B4'
app=
trap 'kill $app ${lapis:-} $wm 2>/dev/null || true; rm -rf "$LEKUK_DATA"' EXIT

gagal=0
salah() { echo "GAGAL: $1" >&2; gagal=1; }
hidup() { kill -0 $app 2>/dev/null || { echo "KCG Notch berhenti sendiri." >&2; cat "$LEKUK_DATA/galat.txt" 2>/dev/null >&2 || true; exit 1; }; }

# Jendela notch jenisnya Dock dan namanya KCG Notch.
cari() {
    jendela=
    for _ in $(seq 60); do
        hidup
        for satu in $(xdotool search --onlyvisible --name '^KCG Notch$' 2>/dev/null || true); do
            if xprop -id "$satu" _NET_WM_WINDOW_TYPE 2>/dev/null | grep -q _DOCK; then jendela=$satu; fi
        done
        [ -z "$jendela" ] || break
        sleep 0.5
    done
    [ -n "$jendela" ] || { echo "Notch tidak muncul." >&2; xwininfo -root -tree >&2; import -window root "$gambar/notch-tidak-muncul.png"; exit 1; }
    sleep 3
    # Pengelola jendela bisa membungkus jendelanya dengan bingkai sendiri; klik ke bingkai itu juga terhitung.
    bingkai=$(xwininfo -id "$jendela" -tree | sed -n 's/.*Parent window id: \(0x[0-9a-f]*\).*/\1/p')
}
tutup() {
    timeout 15 "$program" --tutup || salah "perintah --tutup tidak selesai"
    for _ in $(seq 20); do kill -0 $app 2>/dev/null || return 0; sleep 0.5; done
    salah "KCG Notch tidak mau ditutup lewat --tutup"; kill $app
}

# Pertama kali dibuka: jendela perkenalan.
"$program" & app=$!
sleep 9
hidup
import -window root "$gambar/perkenalan.png"
xdotool search --onlyvisible --name '^KCG Notch$' > /dev/null || salah "jendela perkenalan tidak muncul"
tutup

"$program" --mulai & app=$!
cari
info=$(xprop -id "$jendela" _NET_WM_WINDOW_TYPE _NET_WM_STATE WM_CLASS)
letak=$(xwininfo -id "$jendela")
printf '%s\n%s\n%s\n' "$info" "$letak" "$(xwininfo -id "$jendela" -shape)"
echo "$info" | grep -q _NET_WM_STATE_ABOVE || salah "notch tidak ditandai selalu di atas"
echo "$letak" | grep -Eq 'Absolute upper-left Y: +0$' || salah "notch tidak menempel di tepi atas"

akar=$(xwininfo -root | sed -n 's/.*Window id: \(0x[0-9a-f]*\).*/\1/p')
di_notch() {
    eval "$(xdotool getmouselocation --shell)"
    echo "mouse $X,$Y di jendela $WINDOW (notch $((jendela)), bingkai $((bingkai)), akar $((akar)))"
    [ "$WINDOW" -eq "$((jendela))" ] || { [ "$((bingkai))" -ne "$((akar))" ] && [ "$WINDOW" -eq "$((bingkai))" ]; }
}
warna() { import -window root -crop "1x1+$1+$2" -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p'; }
foto() { import -window root -crop 1000x420+460+0 +repage "$gambar/$1.png"; }
# Kotak terkecil yang memuat semua warna hitam, lalu warna di pojok kiri bawahnya.
pojok() {
    kotak=$(import -window root -crop 1000x420+460+0 +repage png:- | convert png:- -fill white +opaque '#000000' -trim -format '%w %h %X %Y' info:)
    # shellcheck disable=SC2086
    set -- $kotak
    warna $((460 + ${3#+} + 1)) $((${4#+} + $2 - 2))
}

# $1 menamai keadaannya, di gambar dan di pesan.
periksa() {
    xdotool mousemove 960 800; sleep 2
    foto "$1-tertutup"
    [ "$(warna 700 100)" = "#4682B4" ] || salah "$1: area di sekitar notch menutupi layar: $(warna 700 100)"
    # Di sebelah notch tertutup, klik harus sampai ke jendela di bawahnya.
    xdotool mousemove 600 15; sleep 0.5
    if di_notch; then salah "$1: area kosong masih menangkap mouse"; fi
    # Menunjuk notch membukanya, jadi tempat yang tadi kosong sekarang miliknya.
    xdotool mousemove 960 12; sleep 0.2; xdotool mousemove 962 14; sleep 2
    di_notch || salah "$1: notch tertutup tidak menangkap mouse"
    foto "$1-terbuka"
    sudut=$(pojok)
    [ "$(warna 622 200)" = "#000000" ] || salah "$1: notch tidak terbuka saat ditunjuk: $(warna 622 200)"
    xdotool mousemove 700 100; sleep 0.5
    di_notch || salah "$1: notch yang terbuka tidak menangkap mouse"
    xdotool mousemove 960 800; sleep 2.5
    [ "$(warna 622 200)" = "#4682B4" ] || salah "$1: notch tidak menutup setelah ditinggalkan: $(warna 622 200)"
}

periksa tanpa-compositor
picom --backend xrender & lapis=$!
sleep 2
periksa compositor-menyusul
[ "$sudut" = "#4682B4" ] || echo "CATATAN: sudutnya siku bila compositor dinyalakan belakangan: $sudut"

# Yang biasa terjadi: compositor sudah ada sebelum KCG Notch dibuka.
tutup
"$program" --mulai & app=$!
cari
periksa dengan-compositor
[ "$sudut" = "#4682B4" ] || salah "sudut notch tidak membulat: $sudut"

timeout 15 "$program" --mulai || salah "KCG Notch kedua tidak langsung selesai"
hidup
tutup
[ ! -e "$LEKUK_DATA/galat.txt" ] || { cat "$LEKUK_DATA/galat.txt" >&2; salah "ada galat tercatat"; }
[ "$gagal" -eq 0 ] || exit 1
echo "Uji paket Linux lulus."
