#!/bin/sh
# Menjalankan paket yang sudah jadi di layar X11 tiruan, lalu memeriksa jendelanya.
# Butuh: xvfb, openbox, dbus, x11-utils, xdotool. Pakai: dbus-run-session -- xvfb-run -s "-screen 0 1920x1080x24" installer/linux/uji.sh <folder program>
set -eu
program=$1/hanzdeck
LEKUK_DATA=$(mktemp -d)
export LEKUK_DATA
openbox & wm=$!
"$program" & app=$!
trap 'kill $app $wm 2>/dev/null || true; rm -rf "$LEKUK_DATA"' EXIT

jendela=
for _ in $(seq 40); do
    kill -0 $app 2>/dev/null || { echo "HanzDeck berhenti sendiri." >&2; cat "$LEKUK_DATA/galat.txt" 2>/dev/null >&2 || true; exit 1; }
    jendela=$(xdotool search --onlyvisible --name '^HanzDeck$' 2>/dev/null | head -n 1) && [ -n "$jendela" ] && break
    sleep 0.5
done
[ -n "$jendela" ] || { echo "Jendela tidak muncul." >&2; exit 1; }
sleep 2

info=$(xprop -id "$jendela" _NET_WM_WINDOW_TYPE _NET_WM_STATE WM_CLASS)
letak=$(xwininfo -id "$jendela")
bentuk=$(xwininfo -id "$jendela" -shape)
printf '%s\n%s\n%s\n' "$info" "$letak" "$bentuk"
echo "$info" | grep -q _NET_WM_WINDOW_TYPE_DOCK
echo "$info" | grep -q _NET_WM_STATE_ABOVE
echo "$letak" | grep -Eq 'Absolute upper-left Y: +0$'

di_notch() { eval "$(xdotool getmouselocation --shell)"; [ "$WINDOW" = "$jendela" ]; }
# Di sebelah notch tertutup, klik harus sampai ke jendela di bawahnya.
xdotool mousemove 600 15; sleep 0.5
if di_notch; then echo "Area kosong masih menangkap mouse." >&2; exit 1; fi
# Menunjuk notch membukanya, jadi tempat yang tadi kosong sekarang miliknya.
xdotool mousemove 960 15; sleep 1.5
xdotool mousemove 700 100; sleep 0.2
di_notch || { echo "Notch tidak terbuka saat ditunjuk." >&2; exit 1; }

LEKUK_DATA=$LEKUK_DATA timeout 10 "$program" # yang kedua harus langsung selesai
kill -0 $app
[ ! -e "$LEKUK_DATA/galat.txt" ] || { cat "$LEKUK_DATA/galat.txt" >&2; exit 1; }
echo "Uji paket Linux lulus."
