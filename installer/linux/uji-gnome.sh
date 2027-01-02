#!/bin/sh
# Menjalankan paket di GNOME Shell sungguhan tanpa layar, lalu memeriksa bar atas menggantikan panel GNOME.
# Butuh: gnome-shell, xwayland, dbus, imagemagick. Jangan dijalankan di sesi desktop sendiri tanpa dbus-run-session.
# Pakai: dbus-run-session -- sh installer/linux/uji-gnome.sh <folder paket yang berisi pasang.sh> [folder gambar]
set -eu
paket=$(cd "$1" && pwd)
gambar=${2:-$(mktemp -d)}
mkdir -p "$gambar"
gambar=$(cd "$gambar" && pwd)
HOME=$(mktemp -d)
XDG_RUNTIME_DIR=$(mktemp -d)
export HOME XDG_RUNTIME_DIR XDG_CURRENT_DESKTOP=GNOME XDG_SESSION_TYPE=wayland GSETTINGS_BACKEND=keyfile
unset XDG_DATA_HOME XDG_CONFIG_HOME DISPLAY WAYLAND_DISPLAY XAUTHORITY LEKUK_DATA
chmod 700 "$XDG_RUNTIME_DIR"
app=; shell=; sistem=
trap 'kill $app $shell $sistem 2>/dev/null || true' EXIT
# Biasanya dibuat systemd; Mutter menolak folder yang tidak bisa ditulis semua orang.
[ -d /tmp/.X11-unix ] || mkdir -m 1777 /tmp/.X11-unix
# GNOME Shell berhenti bila tidak ada bus sistem; yang kosong sudah cukup.
bus=$(dbus-daemon --session --fork --print-address=1 --print-pid=1)
DBUS_SYSTEM_BUS_ADDRESS=$(echo "$bus" | head -n 1)
sistem=$(echo "$bus" | tail -n 1)
export DBUS_SYSTEM_BUS_ADDRESS

gagal=0
salah() { echo "GAGAL: $1" >&2; gagal=1; }
# Menjalankan JavaScript di dalam GNOME Shell; dibuka oleh --unsafe-mode.
tanya() { gdbus call --session -d org.gnome.Shell -o /org/gnome/Shell -m org.gnome.Shell.Eval "$1" 2>/dev/null | sed -e "s/^(true, '//" -e "s/')\$//" -e 's/^"//' -e 's/"$//'; }
# $1: keadaan yang ditunggu, paling lama 15 detik. $2: pesan bila tidak tercapai.
tunggu() {
    for _ in $(seq 75); do
        if [ "$(tanya "$1")" = true ]; then return 0; fi
        sleep 0.2
    done
    salah "$2"; keadaan
}
foto() { gdbus call --session -d org.gnome.Shell.Screenshot -o /org/gnome/Shell/Screenshot -m org.gnome.Shell.Screenshot.Screenshot false false "$gambar/$1.png" > /dev/null || true; }
JENDELA='global.get_window_actors().map(a=>a.meta_window).filter(w=>w.get_wm_class()==="kcgnotch").map(w=>w.get_frame_rect())'
RUANG='Main.layoutManager.getWorkAreaForMonitor(Main.layoutManager.primaryIndex).y'
PANEL='Main.layoutManager.panelBox.scale_y'
DUA="$JENDELA.length>=2"
keadaan() { echo "  panel $(tanya "$PANEL"), ruang mulai $(tanya "$RUANG"), jendela $(tanya "$JENDELA.map(r=>[r.x,r.y,r.width,r.height].join(' ')).join('; ')")" >&2; }
diganti() { tunggu "$DUA&&$PANEL===0&&$RUANG===32&&$JENDELA.every(r=>r.y===0)" "$1: bar atas tidak menggantikan panel"; }
di_bawah() { tunggu "$DUA&&$PANEL===1&&$JENDELA.every(r=>r.y===32)" "$1: bar atas tidak berada di bawah panel"; }

# Mouse buatan. Keluar dari sebuah jendela baru terbaca XWayland bila mouse bergerak sedikit demi sedikit, seperti yang asli.
mouse() { tanya "(()=>{const C=imports.gi.Clutter;global._uji??=(C.get_default_backend?.()??global.stage.get_context().get_backend()).get_default_seat().create_virtual_device(0);global._uji.notify_absolute_motion(global.get_current_time()*1000,$1,$2)})()" > /dev/null; }
geser() { tanya "(()=>{const G=imports.gi.GLib;let n=$3;G.timeout_add(0,8,()=>{global._uji.notify_relative_motion(global.get_current_time()*1000,$1,$2);return --n>0})})()" > /dev/null; sleep 1; }
klik() { for turun in 1 0; do tanya "global._uji.notify_button(global.get_current_time()*1000,1,$turun)" > /dev/null; sleep 0.1; done; }
# Nama jendela KCG Notch dari yang paling belakang.
URUT='global.get_window_actors().map(a=>a.meta_window).filter(w=>w.get_wm_class()==="kcgnotch").map(w=>w.title).join()'
# Menghitung berapa frame bar sempat digambar di atas notch.
hitung() { tanya "(()=>{const k=global._urut={frame:0,salah:0};global._hitung&&global.stage.disconnect(global._hitung);global._hitung=global.stage.connect('after-paint',()=>{k.frame++;if($URUT!=='Bar atas,KCG Notch')k.salah++})})()" > /dev/null; }

gsettings set org.gnome.shell enabled-extensions "['lain@contoh']"
sh "$paket/pasang.sh"
[ "$(gsettings get org.gnome.shell enabled-extensions)" = "['lain@contoh', 'kcgnotch-panel@kcgnotch']" ] || salah "pasang.sh tidak menyalakan ekstensi: $(gsettings get org.gnome.shell enabled-extensions)"
gsettings set org.gnome.desktop.interface enable-animations false
gsettings set org.gnome.desktop.interface enable-hot-corners false
gsettings set org.gnome.shell welcome-dialog-last-shown-version 999
mkdir -p "$HOME/.local/share/hanzdeck"
atur() { printf '{ "Language": "Indonesian", "KeepOpen": '"${3:-false}"', "BarOn": %s, "BarAutoHide": %s, "BarHeight": 32, "UpdateCheck": false }' "$1" "${2:-false}" > "$HOME/.local/share/hanzdeck/pengaturan.json"; }

gnome-shell --version
gnome-shell --headless --virtual-monitor 1920x1080 --unsafe-mode --wayland-display kcg-uji > "$gambar/gnome-shell.txt" 2>&1 & shell=$!
tunggu '!Main.layoutManager._startingUp' "GNOME Shell tidak menyala"
[ "$gagal" -eq 0 ] || { tail -n 40 "$gambar/gnome-shell.txt" >&2; exit 1; }
tanya 'Main.overview.hide()' > /dev/null
tunggu '!Main.overview.visible' "ikhtisar tidak menutup"
tanya 'Main.layoutManager.panelBox.hide()' > /dev/null; sleep 1; foto gnome-latar; tanya 'Main.layoutManager.panelBox.show()' > /dev/null
DISPLAY=$(sed -n 's/.*public X11 display \(:[0-9]*\).*/\1/p' "$gambar/gnome-shell.txt" | head -n 1)
XAUTHORITY=$(find "$XDG_RUNTIME_DIR" -maxdepth 1 -name '.mutter-Xwaylandauth*' | head -n 1)
export DISPLAY XAUTHORITY
program=$HOME/.local/lib/kcgnotch/kcgnotch
mulai() { "$program" --mulai > "$gambar/kcgnotch.txt" 2>&1 & app=$!; }
berhenti() { kill "$1" "$app"; wait "$app" 2>/dev/null || true; app=; tunggu "$PANEL===1&&$RUANG===32&&$JENDELA.length===0" "$2"; }

atur true; mulai
diganti "mulai"
sleep 1; foto gnome-bar

tanya 'Main.overview.show()' > /dev/null
tunggu "$PANEL===1" "panel tidak tampil di ikhtisar"
foto gnome-ikhtisar
tanya 'Main.overview.hide()' > /dev/null
diganti "setelah ikhtisar"

tanya 'Main.sessionMode.pushMode("unlock-dialog")' > /dev/null
tunggu "Main.sessionMode.isLocked&&$PANEL===1&&$RUANG===32" "panel tidak tampil di layar kunci"
tanya 'Main.sessionMode.popMode("unlock-dialog")' > /dev/null
diganti "setelah layar kunci"

# Menu cepat tetap bisa dibuka dengan Super+S.
tanya 'Main.panel.toggleQuickSettings()' > /dev/null
tunggu 'Main.panel.statusArea.quickSettings.menu.isOpen' "menu cepat tidak terbuka"
foto gnome-menu-cepat
tanya 'Main.panel.closeQuickSettings()' > /dev/null

# GNOME menaikkan bar setiap kali disentuh mouse. Notch harus tetap di atasnya, juga setelah bar sempat hilang karena layar penuh,
# dan tombol sematan di baris atasnya harus bisa diklik.
berhenti -TERM "panel tidak kembali setelah KCG Notch ditutup"
atur true false true; mouse 300 600; mulai
diganti "mulai tersemat"
tumpuk() {
    tunggu "$URUT==='Bar atas,KCG Notch'" "$1: notch tidak berada di atas bar: $(tanya "$URUT")"
    sleep 1; hitung; mouse 300 600; mouse 300 15; sleep 0.5; mouse 500 15; klik; sleep 0.5
    [ "$(tanya 'global._urut.frame>0&&global._urut.salah===0')" = true ] || salah "$1: bar tampil di atas notch: $(tanya 'JSON.stringify(global._urut)')"
}
tumpuk "mouse di bar"; foto gnome-tersemat
warna_di() { foto warna; convert "$gambar/warna.png" -crop "1x1+$1+$2" -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p'; }
[ "$(warna_di 1000 180)" = "#000000" ] || salah "notch tidak tersemat terbuka"
mouse 1242 26; sleep 0.5; klik; sleep 0.5; geser 0 30 15
[ "$(warna_di 1000 180)" != "#000000" ] || salah "notch tidak menutup setelah sematannya dilepas"
foto gnome-lepas
berhenti -TERM "panel tidak kembali setelah sematan dilepas"

# Bar yang sembunyi otomatis tidak memesan ruang; kolom cari di ikhtisar tetap harus di bawah panel.
atur true true; mulai
tunggu "$DUA&&$PANEL===0&&$RUANG===0" "bar yang sembunyi otomatis masih menyisakan ruang panel"
# Barnya muncul saat mouse di tepi atas dan pergi sesudahnya, walaupun mouse tidak pernah melewati jendela X11.
# Warna di tempat bar, jauh dari notch dan isinya.
warna() { foto warna; convert "$gambar/warna.png" -crop 1x1+300+10 -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p'; }
# $1: "ada" atau "tidak". $2: pesan.
bar() {
    for _ in $(seq 20); do
        if [ "$(warna)" = "$latar" ]; then ada=tidak; else ada=ada; fi
        if [ "$ada" = "$1" ]; then return 0; fi
        sleep 0.3
    done
    salah "$2"
}
mouse 300 600; sleep 4; latar=$(convert "$gambar/gnome-latar.png" -crop 1x1+300+10 -depth 8 txt:- | sed -n 's/.*\(#[0-9A-F]\{6\}\).*/\1/p')
bar tidak "bar yang sembunyi otomatis tidak sembunyi"
mouse 300 40; mouse 300 0; bar ada "bar tidak muncul saat mouse di tepi atas"
sleep 1; bar ada "bar pergi selagi mouse masih di atasnya"
foto gnome-muncul
mouse 300 600; bar tidak "bar tidak pergi setelah mouse menjauh"

# Gaya yang dipasang ekstensi lain tidak boleh hilang.
tanya 'Main.overview.searchEntry.get_parent().set_style("padding-top: 1px;")' > /dev/null
tanya 'Main.overview.show()' > /dev/null
tunggu "$PANEL===1&&Main.overview.searchEntry.get_transformed_position()[1]>=32" "kolom cari di ikhtisar tertutup panel"
sleep 1; [ "$(tanya "$RUANG")" = 0 ] || salah "ruang jendela berubah setiap kali ikhtisar dibuka: $(tanya "$RUANG")"
foto gnome-ikhtisar-otomatis
tanya 'Main.overview.hide()' > /dev/null
tunggu "$PANEL===0" "panel tidak hilang lagi setelah ikhtisar"
berhenti -TERM "panel tidak kembali setelah KCG Notch ditutup"
tunggu 'Main.overview.searchEntry.get_parent().get_style()==="padding-top: 1px;"' "gaya kolom cari milik ekstensi lain hilang"
tanya 'Main.overview.searchEntry.get_parent().set_style(null)' > /dev/null
atur true; mulai
diganti "bar tetap tampil"

# Ekstensi lain mengambil panelnya, seperti Dash to Panel, lalu melepasnya lagi.
tanya '(()=>{const l=Main.layoutManager,b=l.panelBox;l.removeChrome(b);global._wadah=new b.constructor();l.addChrome(global._wadah);global._wadah.add_child(b)})()' > /dev/null
tunggu "$PANEL===1" "panel yang dipakai ekstensi lain tetap tersembunyi"
tanya '(()=>{const l=Main.layoutManager,b=l.panelBox;global._wadah.remove_child(b);l.removeChrome(global._wadah);l.addChrome(b,{affectsStruts:true,trackFullscreen:true})})()' > /dev/null
diganti "panel dilepas ekstensi lain"

# Ekstensi yang dimatikan mengembalikan panel dan menurunkan bar; dinyalakan lagi, KCG Notch memintanya sendiri.
tanya 'Main.extensionManager.disableExtension("kcgnotch-panel@kcgnotch")' > /dev/null
di_bawah "ekstensi dimatikan"
foto gnome-tanpa-ekstensi
tanya 'Main.extensionManager.enableExtension("kcgnotch-panel@kcgnotch")' > /dev/null
diganti "ekstensi dinyalakan lagi"

berhenti -KILL "panel tidak kembali setelah KCG Notch berhenti mendadak"
mulai
diganti "dibuka lagi"
berhenti -TERM "panel tidak kembali setelah KCG Notch dibuka lagi"

# Tanpa bar atas, panel GNOME dibiarkan dan notch menempel di bawahnya.
atur false; mulai
tunggu "$JENDELA.length>0&&$JENDELA.every(r=>r.y===32)&&$PANEL===1" "notch tanpa bar tidak berada di bawah panel"
foto gnome-tanpa-bar
berhenti -TERM "KCG Notch tanpa bar tidak berhenti"

if grep -n 'kcgnotch-panel' "$gambar/gnome-shell.txt"; then salah "ekstensinya mencatat galat"; fi
[ ! -e "$HOME/.local/share/hanzdeck/galat.txt" ] || { cat "$HOME/.local/share/hanzdeck/galat.txt" >&2; salah "ada galat tercatat"; }

# Dipasang ulang: yang dimatikan pengguna tidak dinyalakan lagi. Dicopot: daftarnya bersih dan isi lain tetap.
gsettings set org.gnome.shell enabled-extensions "['lain@contoh']"
sh "$paket/pasang.sh" > /dev/null
[ "$(gsettings get org.gnome.shell enabled-extensions)" = "['lain@contoh']" ] || salah "pemasangan ulang menyalakan ekstensi yang dimatikan"
for daftar in "['kcgnotch-panel@kcgnotch']=@as []" "['kcgnotch-panel@kcgnotch', 'a@b']=['a@b']" "['a@b', 'kcgnotch-panel@kcgnotch', 'c@d']=['a@b', 'c@d']"; do
    mkdir -p "$HOME/.local/share/gnome-shell/extensions/kcgnotch-panel@kcgnotch"
    gsettings set org.gnome.shell enabled-extensions "${daftar%=*}"
    sh "$paket/copot.sh" > /dev/null
    [ "$(gsettings get org.gnome.shell enabled-extensions)" = "${daftar#*=}" ] || salah "copot.sh: ${daftar%=*} menjadi $(gsettings get org.gnome.shell enabled-extensions)"
done
[ ! -e "$HOME/.local/share/gnome-shell/extensions/kcgnotch-panel@kcgnotch" ] || salah "copot.sh meninggalkan ekstensi"

[ "$gagal" -eq 0 ] || exit 1
echo "Uji GNOME lulus."
