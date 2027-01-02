#!/bin/sh
# Mencopot KCG Notch. Pengaturan dan data pengguna dibiarkan.
set -eu

data=${XDG_DATA_HOME:-$HOME/.local/share}
atur=${XDG_CONFIG_HOME:-$HOME/.config}
tujuan=$HOME/.local/lib/kcgnotch

if [ -f "$tujuan/kcgnotch" ]; then rm -rf "$tujuan"; fi
# Tautan yang tersisa dari nama lamanya.
if [ -L "$HOME/.local/lib/hanzdeck/hanzdeck" ]; then rm -rf "$HOME/.local/lib/hanzdeck"; fi
if [ -L "$HOME/.local/bin/kcgnotch" ]; then rm -f "$HOME/.local/bin/kcgnotch"; fi
rm -f "$data/applications/kcgnotch.desktop" "$atur/autostart/kcgnotch.desktop" "$data/icons/hicolor/256x256/apps/kcgnotch.png"

ekstensi=kcgnotch-panel@kcgnotch
if [ -d "$data/gnome-shell/extensions/$ekstensi" ]; then
    # Dikeluarkan dari daftar dulu, jadi GNOME mematikannya dan panelnya kembali.
    if daftar=$(gsettings get org.gnome.shell enabled-extensions 2>/dev/null); then
        baru=$(printf '%s\n' "$daftar" | sed "s/, '$ekstensi'//; s/'$ekstensi', //; s/'$ekstensi'//")
        if [ "$baru" = "[]" ]; then baru='@as []'; fi
        if [ "$baru" != "$daftar" ]; then gsettings set org.gnome.shell enabled-extensions "$baru" || true; fi
    fi
    rm -rf "$data/gnome-shell/extensions/$ekstensi"
fi

echo "KCG Notch sudah dicopot. Datanya masih ada di ${data}/hanzdeck."
