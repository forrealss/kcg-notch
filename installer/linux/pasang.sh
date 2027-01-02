#!/bin/sh
# Memasang KCG Notch untuk pengguna ini saja, tanpa root.
# Pakai: ./pasang.sh [--mulai-otomatis]
set -eu

if [ "$(id -u)" -eq 0 ]; then
    echo "Jangan memakai sudo: KCG Notch dipasang untuk satu pengguna." >&2
    exit 1
fi
case "${1:-}" in
    ''|--mulai-otomatis) ;;
    *) echo "Pilihan tidak dikenal: $1" >&2; exit 2 ;;
esac

asal=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
data=${XDG_DATA_HOME:-$HOME/.local/share}
atur=${XDG_CONFIG_HOME:-$HOME/.config}
tujuan=$HOME/.local/lib/kcgnotch

[ -f "$asal/kcgnotch/kcgnotch" ] || { echo "Berkas program tidak ditemukan di $asal/kcgnotch." >&2; exit 1; }
# Hanya folder yang memang berisi KCG Notch yang boleh diganti.
if [ -e "$tujuan" ] && [ ! -f "$tujuan/kcgnotch" ]; then
    echo "$tujuan sudah ada, tetapi bukan KCG Notch. Pindahkan dulu." >&2
    exit 1
fi

# KCG Notch yang sedang berjalan ditutup dulu. Pembaruan dari dalam aplikasi menutup dan membukanya sendiri.
if [ -z "${KCGNOTCH_PEMBARUAN:-}${HANZDECK_PEMBARUAN:-}" ] && [ -n "${DISPLAY:-}" ]; then "$asal/kcgnotch/kcgnotch" --tutup || true; fi

mkdir -p "$HOME/.local/lib" "$HOME/.local/bin" "$data/applications" "$data/icons/hicolor/256x256/apps"
# Disalin lengkap dulu, baru menggantikan yang lama, supaya pemasangan yang terputus tidak merusaknya.
rm -rf "$tujuan.baru"
cp -R "$asal/kcgnotch" "$tujuan.baru"
chmod 755 "$tujuan.baru/kcgnotch"
rm -rf "$tujuan"
mv "$tujuan.baru" "$tujuan"

ln -sf "$tujuan/kcgnotch" "$HOME/.local/bin/kcgnotch"
cp "$asal/kcgnotch.png" "$data/icons/hicolor/256x256/apps/kcgnotch.png"
sed "s|@BERKAS@|$tujuan/kcgnotch|" "$asal/kcgnotch.desktop" > "$data/applications/kcgnotch.desktop"
if [ "${1:-}" = "--mulai-otomatis" ]; then
    mkdir -p "$atur/autostart"
    # --mulai: dibuka desktop, jadi tidak menampilkan jendela perkenalan.
    sed "s|@BERKAS@\"|$tujuan/kcgnotch\" --mulai|" "$asal/kcgnotch.desktop" | sed '/^Actions=/d; /^\[Desktop Action/,$d' > "$atur/autostart/kcgnotch.desktop"
fi

# Ekstensi kecil yang menyembunyikan panel GNOME selama bar atas KCG Notch menyala; panelnya tidak bisa disembunyikan dari luar GNOME Shell.
ekstensi=kcgnotch-panel@kcgnotch
masuk_lagi=
if command -v gnome-shell > /dev/null 2>&1 && [ -d "$asal/gnome/$ekstensi" ]; then
    rumah=$data/gnome-shell/extensions/$ekstensi
    if [ ! -d "$rumah" ]; then masuk_lagi=1; fi
    rm -rf "$rumah"
    mkdir -p "$data/gnome-shell/extensions"
    cp -R "$asal/gnome/$ekstensi" "$rumah"
    # Hanya dinyalakan saat pertama dipasang, supaya pembaruan tidak menyalakan lagi yang sengaja dimatikan pengguna.
    if [ -n "$masuk_lagi" ] && daftar=$(gsettings get org.gnome.shell enabled-extensions 2>/dev/null); then
        case $daftar in
            *"'$ekstensi'"*) ;;
            *"'"*) gsettings set org.gnome.shell enabled-extensions "${daftar%]}, '$ekstensi']" || true ;;
            *) gsettings set org.gnome.shell enabled-extensions "['$ekstensi']" || true ;;
        esac
    fi
fi

# Dulu bernama HanzDeck. Datanya tetap dipakai, jadi yang dipindahkan hanya program dan pintasannya.
lama=$HOME/.local/lib/hanzdeck
if [ -f "$atur/autostart/hanzdeck.desktop" ]; then
    if [ ! -e "$atur/autostart/kcgnotch.desktop" ]; then
        sed "s|$lama/hanzdeck|$tujuan/kcgnotch|g; s|^Name=HanzDeck|Name=KCG Notch|; s|=hanzdeck\$|=kcgnotch|" "$atur/autostart/hanzdeck.desktop" > "$atur/autostart/kcgnotch.desktop"
    fi
    rm -f "$atur/autostart/hanzdeck.desktop"
fi
if [ -L "$HOME/.local/bin/hanzdeck" ]; then rm -f "$HOME/.local/bin/hanzdeck"; fi
rm -f "$data/applications/hanzdeck.desktop" "$data/icons/hicolor/256x256/apps/hanzdeck.png"
if [ -e "$lama/hanzdeck" ]; then
    rm -rf "$lama"
    # HanzDeck yang memperbarui dirinya membuka lagi program di alamat lamanya. Pemasangan berikutnya membuang tautan ini.
    if [ -n "${HANZDECK_PEMBARUAN:-}" ]; then mkdir -p "$lama"; ln -s "$tujuan/kcgnotch" "$lama/hanzdeck"; fi
fi

echo "KCG Notch terpasang. Buka dari menu aplikasi, atau jalankan: $HOME/.local/bin/kcgnotch"
if [ -n "$masuk_lagi" ]; then echo "Supaya bar atas bisa menggantikan panel GNOME, keluar dari sesi lalu masuk lagi."; fi
