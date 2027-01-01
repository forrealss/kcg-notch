#!/bin/sh
# Menyalakan Dock, bar atas, Stage, dan widget sekaligus, lalu mencoba pintasan, tangkapan layar, notifikasi, dan Pengaturan.
# Butuh: xvfb, openbox, picom, dbus, xdotool, imagemagick, hsetroot, dunst, libnotify-bin, xterm.
# Pakai: dbus-run-session -- xvfb-run -s "-screen 0 1920x1080x24" installer/linux/uji-lengkap.sh <folder program> [folder gambar]
set -eu
program=$1/kcgnotch
gambar=${2:-$(mktemp -d)}
mkdir -p "$gambar"
LEKUK_DATA=$(mktemp -d)
HOME=$(mktemp -d)
export LEKUK_DATA HOME
unset XDG_DATA_HOME XDG_CONFIG_HOME
trap 'kill ${app:-} ${lapis:-} ${wm:-} ${kabar:-} ${xt:-} 2>/dev/null || true; rm -rf "$LEKUK_DATA" "$HOME"' EXIT

gagal=0
salah() { echo "GAGAL: $1" >&2; gagal=1; }
foto() { import -window root "$gambar/$1.png"; }
hidup() { kill -0 $app 2>/dev/null || { echo "KCG Notch berhenti sendiri setelah: $1" >&2; cat "$LEKUK_DATA/galat.txt" 2>/dev/null >&2 || true; exit 1; }; }

openbox & wm=$!
sleep 1
hsetroot -solid '#4682B4'
# Tanpa penggambaran sebagian: di layar tiruan, picom meninggalkan bekas jendela yang mengecil.
picom --backend xrender --no-use-damage & lapis=$!
dunst & kabar=$!
xterm -T "Terminal Uji" -geometry 80x24+300+300 & xt=$!
sleep 2

cat > "$LEKUK_DATA/pengaturan.json" <<'J'
{ "Language": "Indonesian", "DockOn": true, "DockSeeded": true, "BarOn": true, "StageOn": true, "WidgetsOn": true, "WindowsNotifications": true, "CaptureCopy": true, "CaptureSave": true,
  "Widgets": [ { "Id": "a", "Kind": "Clock", "Size": "Wide", "X": 1500, "Y": 120 }, { "Id": "b", "Kind": "System", "Size": "Large", "X": 1500, "Y": 420 } ] }
J
"$program" --mulai & app=$!
sleep 12
hidup "mulai"
xdotool mousemove 960 800; sleep 1
foto lengkap-desktop
xwininfo -root -tree | grep -i 'kcgnotch\|Terminal Uji' || true
akar=$(($(xwininfo -root | sed -n 's/.*Window id: \(0x[0-9a-f]*\).*/\1/p')))
# Jendela Dock dan bar selebar layar, tetapi klik di bagian yang kosong harus sampai ke bawahnya.
di() { xdotool mousemove "$1" "$2"; sleep 0.6; xdotool getmouselocation --shell | sed -n 's/^WINDOW=//p'; }
[ "$(di 300 1000)" = "$akar" ] || salah "area kosong di samping Dock menangkap mouse"
[ "$(di 1200 400)" = "$akar" ] || salah "tengah layar menangkap mouse"
[ "$(di 960 1050)" != "$akar" ] || salah "Dock tidak menangkap mouse"
[ "$(di 1580 500)" != "$akar" ] || salah "widget tidak menangkap mouse"
xdotool mousemove 960 800; sleep 1

# Pintasan: Ctrl+Alt+N menyematkan notch, lalu melepasnya.
xdotool key ctrl+alt+n; sleep 2; hidup "Ctrl+Alt+N"
foto lengkap-sematan
[ "$(import -window root -crop 1x1+622+150 -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p')" = "#000000" ] || salah "pintasan Ctrl+Alt+N tidak membuka notch"
xdotool key ctrl+alt+n; sleep 2

# Tangkapan seluruh layar langsung tersimpan sebagai berkas.
xdotool key ctrl+shift+3; sleep 4; hidup "tangkapan layar"
foto lengkap-tangkapan
find "$HOME" -name '*.png' | grep -q . || salah "tangkapan layar tidak tersimpan"

# Kotak pencarian menerima ketikan.
xdotool key ctrl+alt+f; sleep 2; xdotool type --delay 60 "2+3*4"; sleep 2; hidup "pencarian"
foto lengkap-pencarian
xdotool key Escape; sleep 1
xdotool mousemove 960 800; sleep 1

notify-send -a "Uji" "Rapat dimulai" "Lima menit lagi" || salah "notify-send gagal"
sleep 2; hidup "notifikasi"
foto lengkap-notifikasi

# Ikon roda gigi ada di ujung kanan deretan halaman.
sleep 5
xdotool mousemove 960 45; sleep 0.2; xdotool mousemove 962 50; sleep 2
foto lengkap-notch-bar
"$program" & sleep 3; hidup "dibuka lagi"
foto lengkap-dibuka-lagi

# Dock: klik kanan membuka menu.
xdotool mousemove 960 1050; sleep 1.5
foto lengkap-dock
xdotool click 3; sleep 1.5; hidup "menu Dock"
foto lengkap-dock-menu
xdotool key Escape; sleep 0.5

timeout 15 "$program" --tutup || salah "perintah --tutup tidak selesai"
sleep 3
if kill -0 $app 2>/dev/null; then salah "KCG Notch tidak menutup"; fi
# Layar berskala 150%: notch tetap di tengah atas, dan ukurannya ikut membesar.
rm -f "$LEKUK_DATA/pengaturan.json"
AVALONIA_GLOBAL_SCALE_FACTOR=1.5 "$program" --mulai & app=$!
sleep 9; hidup "skala 150%"
# Panel desktop di tepi atas, seperti di GNOME: notch turun ke bawahnya, lalu naik lagi saat panelnya hilang.
letak_notch() {
    for satu in $(xdotool search --onlyvisible --name '^KCG Notch$'); do
        if xprop -id "$satu" _NET_WM_WINDOW_TYPE | grep -q _DOCK; then xwininfo -id "$satu" | sed -n 's/.*Absolute upper-left Y: *//p'; fi
    done
}
terminal=$(xdotool search --name '^Terminal Uji$' | head -n 1)
xprop -id "$terminal" -f _NET_WM_STRUT_PARTIAL 32c -set _NET_WM_STRUT_PARTIAL '0, 0, 30, 0, 0, 0, 0, 0, 0, 1919, 0, 0'
sleep 2
[ "$(letak_notch)" = 30 ] || salah "notch tidak turun ke bawah panel desktop: $(letak_notch)"
foto lengkap-panel
xprop -id "$terminal" -remove _NET_WM_STRUT_PARTIAL
sleep 2
[ "$(letak_notch)" = 0 ] || salah "notch tidak naik lagi setelah panelnya hilang: $(letak_notch)"
xdotool mousemove 960 900; sleep 1.5
foto lengkap-skala-tertutup
xdotool mousemove 960 12; sleep 0.2; xdotool mousemove 962 14; sleep 2
foto lengkap-skala
for x in 520 1400; do [ "$(import -window root -crop "1x1+$x+200" -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p')" = "#000000" ] || salah "notch di layar 150% tidak di tengah atau tidak membesar"; done
timeout 15 "$program" --tutup || true
sleep 2

[ ! -e "$LEKUK_DATA/galat.txt" ] || { cat "$LEKUK_DATA/galat.txt" >&2; salah "ada galat tercatat"; }
[ "$gagal" -eq 0 ] || exit 1
echo "Uji lengkap lulus."
