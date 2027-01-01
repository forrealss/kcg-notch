#!/bin/sh
# Memasang HanzDeck untuk pengguna ini saja, tanpa root.
# Pakai: ./pasang.sh [--mulai-otomatis]
set -eu

if [ "$(id -u)" -eq 0 ]; then
    echo "Jangan memakai sudo: HanzDeck dipasang untuk satu pengguna." >&2
    exit 1
fi
case "${1:-}" in
    ''|--mulai-otomatis) ;;
    *) echo "Pilihan tidak dikenal: $1" >&2; exit 2 ;;
esac

asal=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
data=${XDG_DATA_HOME:-$HOME/.local/share}
atur=${XDG_CONFIG_HOME:-$HOME/.config}
tujuan=$HOME/.local/lib/hanzdeck

[ -f "$asal/hanzdeck/hanzdeck" ] || { echo "Berkas program tidak ditemukan di $asal/hanzdeck." >&2; exit 1; }
# Hanya folder yang memang berisi HanzDeck yang boleh diganti.
if [ -e "$tujuan" ] && [ ! -f "$tujuan/hanzdeck" ]; then
    echo "$tujuan sudah ada, tetapi bukan HanzDeck. Pindahkan dulu." >&2
    exit 1
fi

# HanzDeck yang sedang berjalan ditutup dulu. Pembaruan dari dalam aplikasi menutup dan membukanya sendiri.
if [ -z "${HANZDECK_PEMBARUAN:-}" ] && [ -n "${DISPLAY:-}" ]; then "$asal/hanzdeck/hanzdeck" --tutup || true; fi

mkdir -p "$HOME/.local/lib" "$HOME/.local/bin" "$data/applications" "$data/icons/hicolor/256x256/apps"
# Disalin lengkap dulu, baru menggantikan yang lama, supaya pemasangan yang terputus tidak merusaknya.
rm -rf "$tujuan.baru"
cp -R "$asal/hanzdeck" "$tujuan.baru"
chmod 755 "$tujuan.baru/hanzdeck"
rm -rf "$tujuan"
mv "$tujuan.baru" "$tujuan"

ln -sf "$tujuan/hanzdeck" "$HOME/.local/bin/hanzdeck"
cp "$asal/hanzdeck.png" "$data/icons/hicolor/256x256/apps/hanzdeck.png"
sed "s|@BERKAS@|$tujuan/hanzdeck|" "$asal/hanzdeck.desktop" > "$data/applications/hanzdeck.desktop"
if [ "${1:-}" = "--mulai-otomatis" ]; then
    mkdir -p "$atur/autostart"
    # --mulai: dibuka desktop, jadi tidak menampilkan jendela perkenalan.
    sed "s|@BERKAS@\"|$tujuan/hanzdeck\" --mulai|" "$asal/hanzdeck.desktop" | sed '/^Actions=/d; /^\[Desktop Action/,$d' > "$atur/autostart/hanzdeck.desktop"
fi

echo "HanzDeck terpasang. Buka dari menu aplikasi, atau jalankan: $HOME/.local/bin/hanzdeck"
