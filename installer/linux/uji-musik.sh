#!/bin/sh
# Memasang paketnya ke folder rumah sementara, mengendalikan pemutar sungguhan lewat notch, lalu mencopotnya.
# Butuh: xvfb, openbox, dbus, xdotool, imagemagick, hsetroot, mpv, mpv-mpris, playerctl.
# Pakai: dbus-run-session -- xvfb-run -s "-screen 0 1920x1080x24" installer/linux/uji-musik.sh <folder paket> [folder gambar]
set -eu
paket=$1
gambar=${2:-$(mktemp -d)}
mkdir -p "$gambar"
HOME=$(mktemp -d)
export HOME
unset XDG_DATA_HOME XDG_CONFIG_HOME LEKUK_DATA
trap 'kill ${app:-} ${lagu:-} ${wm:-} 2>/dev/null || true; rm -rf "$HOME"' EXIT

gagal() { echo "GAGAL: $1" >&2; cat "$HOME/.local/share/hanzdeck/galat.txt" 2>/dev/null >&2 || true; exit 1; }
# Menunggu sampai 10 detik.
tunggu() { for _ in $(seq 20); do if [ "$(playerctl -p mpv "$1" 2>/dev/null)" = "$2" ]; then return 0; fi; sleep 0.5; done; return 1; }

# HanzDeck, nama lamanya, memperbarui dirinya menjadi KCG Notch.
mkdir -p "$HOME/.local/lib/hanzdeck" "$HOME/.local/bin" "$HOME/.config/autostart" "$HOME/.local/share/applications"
printf '#!/bin/sh\n' > "$HOME/.local/lib/hanzdeck/hanzdeck"
ln -s "$HOME/.local/lib/hanzdeck/hanzdeck" "$HOME/.local/bin/hanzdeck"
printf '[Desktop Entry]\nType=Application\nName=HanzDeck\nExec="%s" --mulai\nIcon=hanzdeck\n' "$HOME/.local/lib/hanzdeck/hanzdeck" | tee "$HOME/.local/share/applications/hanzdeck.desktop" > "$HOME/.config/autostart/hanzdeck.desktop"
HANZDECK_PEMBARUAN=1 "$paket/pasang.sh"
[ "$(readlink -f "$HOME/.local/lib/hanzdeck/hanzdeck")" = "$(readlink -f "$HOME/.local/lib/kcgnotch/kcgnotch")" ] || gagal "HanzDeck tidak bisa membuka penggantinya"
grep -qx "Exec=\"$HOME/.local/lib/kcgnotch/kcgnotch\" --mulai" "$HOME/.config/autostart/kcgnotch.desktop" || gagal "mulai otomatis tidak ikut pindah"
for berkas in .local/bin/hanzdeck .local/share/applications/hanzdeck.desktop .config/autostart/hanzdeck.desktop; do
    [ ! -e "$HOME/$berkas" ] && [ ! -L "$HOME/$berkas" ] || gagal "$berkas masih ada setelah namanya berganti"
done

"$paket/pasang.sh" --mulai-otomatis
[ ! -e "$HOME/.local/lib/hanzdeck" ] || gagal "tautan nama lama tidak dibuang"
"$paket/pasang.sh" # memasang ulang di atas yang lama juga harus bisa
for berkas in .local/bin/kcgnotch .local/share/applications/kcgnotch.desktop .config/autostart/kcgnotch.desktop .local/share/icons/hicolor/256x256/apps/kcgnotch.png; do
    [ -e "$HOME/$berkas" ] || gagal "$berkas tidak terpasang"
done
grep -qx "Exec=\"$HOME/.local/lib/kcgnotch/kcgnotch\"" "$HOME/.local/share/applications/kcgnotch.desktop" || gagal "alamat program di menu salah"

openbox & wm=$!
sleep 1
hsetroot -solid '#4682B4'
"$HOME/.local/bin/kcgnotch" --mulai & app=$!
sleep 9
# Pemutar dibuka sesudah notch, supaya terbukti perubahannya diikuti.
mpv --no-terminal --ao=null --vo=null --force-media-title="Lagu Uji KCG Notch" av://lavfi:sine=frequency=440:duration=300 & lagu=$!
tunggu status Playing || gagal "mpv tidak memutar"
sleep 2
import -window root -crop 1000x320+460+0 +repage "$gambar/musik-tertutup.png"
xdotool mousemove 960 15; sleep 0.2; xdotool mousemove 962 16; sleep 2.5
import -window root -crop 1000x320+460+0 +repage "$gambar/musik-terbuka.png"

xdotool mousemove 1200 143; sleep 0.5; xdotool click 1
tunggu status Paused || gagal "tombol jeda tidak sampai ke pemutar"
sleep 1
xdotool click 1
tunggu status Playing || gagal "tombol putar tidak sampai ke pemutar"
kill $lagu; sleep 1.5
import -window root -crop 1000x320+460+0 +repage "$gambar/musik-selesai.png"
kill -0 $app || gagal "KCG Notch berhenti"
[ "$(stat -c %a "$HOME/.local/share/hanzdeck")" = 700 ] || gagal "folder data bisa dibaca pengguna lain"
[ ! -e "$HOME/.local/share/hanzdeck/galat.txt" ] || gagal "ada galat tercatat"
kill $app; sleep 1

"$paket/copot.sh"
for berkas in .local/lib/kcgnotch .local/bin/kcgnotch .local/share/applications/kcgnotch.desktop .config/autostart/kcgnotch.desktop; do
    [ ! -e "$HOME/$berkas" ] || gagal "$berkas masih ada setelah dicopot"
done
[ -d "$HOME/.local/share/hanzdeck" ] || gagal "data pengguna ikut terhapus"
echo "Uji pemasangan dan musik lulus."
