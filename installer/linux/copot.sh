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

echo "KCG Notch sudah dicopot. Datanya masih ada di ${data}/hanzdeck."
