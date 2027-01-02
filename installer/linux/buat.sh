#!/bin/sh
# Membuat paket Linux di artifacts/linux. Bisa dijalankan di Linux maupun di Git Bash Windows.
# BETA mengisi nomor beta, yang dipakai pencari pembaruan di dalam aplikasi.
set -eu
cd "$(dirname -- "$0")/../.."

versi=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' Directory.Build.props)
[ -n "$versi" ] || { echo "Nomor versi tidak ditemukan." >&2; exit 1; }
nama=KcgNotch-$versi-linux-x64
keluar=artifacts/linux

rm -rf "$keluar"
mkdir -p "$keluar/$nama"
dotnet publish src/Lekuk.App.Linux -c Release -r linux-x64 --self-contained -p:DebugType=none -p:Beta="${BETA:-0}" -o "$keluar/$nama/kcgnotch" --nologo -v q
cp installer/linux/pasang.sh installer/linux/copot.sh installer/linux/kcgnotch.desktop src/Lekuk.App.Linux/Aset/kcgnotch.png "$keluar/$nama/"
cp -R installer/linux/gnome "$keluar/$nama/gnome"

# Windows tidak menyimpan izin jalan, jadi ditetapkan di dalam arsipnya.
tar -C "$keluar" --owner=0 --group=0 --numeric-owner --mode='u+rwX,go+rX,go-w' --exclude='*.sh' --exclude="$nama/kcgnotch/kcgnotch" -cf "$keluar/$nama.tar" "$nama"
tar -C "$keluar" --owner=0 --group=0 --numeric-owner --mode=755 -rf "$keluar/$nama.tar" "$nama/pasang.sh" "$nama/copot.sh" "$nama/kcgnotch/kcgnotch"
gzip "$keluar/$nama.tar"
(cd "$keluar" && sha256sum "$nama.tar.gz" > "$nama.tar.gz.sha256")
echo "Selesai: $keluar/$nama.tar.gz"
