#!/bin/sh
# Mencopot HanzDeck. Pengaturan dan data pengguna dibiarkan.
set -eu

data=${XDG_DATA_HOME:-$HOME/.local/share}
atur=${XDG_CONFIG_HOME:-$HOME/.config}
tujuan=$HOME/.local/lib/hanzdeck

if [ -f "$tujuan/hanzdeck" ]; then rm -rf "$tujuan"; fi
if [ -L "$HOME/.local/bin/hanzdeck" ]; then rm -f "$HOME/.local/bin/hanzdeck"; fi
rm -f "$data/applications/hanzdeck.desktop" "$atur/autostart/hanzdeck.desktop" "$data/icons/hicolor/256x256/apps/hanzdeck.png"

echo "HanzDeck sudah dicopot. Datanya masih ada di ${data}/hanzdeck."
