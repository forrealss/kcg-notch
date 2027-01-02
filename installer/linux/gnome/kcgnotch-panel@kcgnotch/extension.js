// Panel GNOME hanya bisa disembunyikan dari dalam GNOME Shell. Ekstensi ini melakukannya selama diminta KCG Notch lewat D-Bus
// (TopPanel.cs di Lekuk.Linux), dan mengembalikannya begitu KCG Notch memintanya, ditutup, atau berhenti mendadak.
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import St from 'gi://St';

import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';

const PATH = '/org/kcgnotch/Panel', NAME = 'org.kcgnotch.Panel';
// Ready: ekstensinya hidup atau mati, atau panelnya diambil dan dilepas ekstensi lain. Tinggi panel selalu bagian dari tinggi layarnya,
// dan letak mouse bagian dari seluruh layar, karena skala X11 berbeda dengan skala GNOME.
const FACE = `<node><interface name="${NAME}">
  <method name="Hide"><arg type="b" direction="out"/></method>
  <method name="Show"><arg type="d" direction="out"/></method>
  <property name="Hidden" type="b" access="read"/>
  <signal name="Ready"><arg type="b"/><arg type="d"/></signal>
  <signal name="Pointer"><arg type="b"/><arg type="d"/><arg type="d"/></signal>
</interface></node>`;

export default class KcgNotchPanel extends Extension {
    enable() {
        this._guests = new Map(); // nama D-Bus yang meminta, dan nomor pengawasnya
        this._hidden = false;
        this._struts = true;
        Main.overview.connectObject('showing', () => this._draw(), 'hidden', () => this._draw(), this);
        Main.sessionMode.connectObject('updated', () => this._draw(), this);
        // Ekstensi lain, misalnya Dash to Panel atau Just Perfection, bisa mengambil dan melepas panelnya kapan saja.
        Main.layoutManager.panelBox.connectObject('parent-set', () => this._later(), this);
        Main.panel.connectObject('parent-set', () => this._later(), this);
        this._door = Gio.DBusExportedObject.wrapJSObject(FACE, this);
        this._door.export(Gio.DBus.session, PATH);
        // KCG Notch yang sudah berjalan lebih dulu meminta lagi.
        this._tell(true);
    }

    // Mode 'unlock-dialog' dipakai supaya ruang jendela tidak berubah setiap kali layar dikunci. Panelnya sendiri tetap tampil di sana.
    disable() {
        if (this._idle) GLib.source_remove(this._idle);
        this._idle = 0;
        for (const watch of this._guests.values()) Gio.bus_unwatch_name(watch);
        this._guests.clear();
        this._sync();
        Main.overview.disconnectObject(this);
        Main.sessionMode.disconnectObject(this);
        Main.layoutManager.panelBox.disconnectObject(this);
        Main.panel.disconnectObject(this);
        this._tell(false);
        this._door.flush();
        this._door.unexport();
        this._door = null;
        this._guests = null;
    }

    get Hidden() {
        return this._hidden;
    }

    HideAsync(_, call) {
        const guest = call.get_sender();
        if (!this._guests.has(guest))
            this._guests.set(guest, Gio.bus_watch_name_on_connection(Gio.DBus.session, guest, Gio.BusNameWatcherFlags.NONE, null, () => this._leave(guest)));
        this._sync();
        call.return_value(new GLib.Variant('(b)', [this._hidden]));
    }

    ShowAsync(_, call) {
        this._leave(call.get_sender());
        call.return_value(new GLib.Variant('(d)', [this._share()]));
    }

    _leave(guest) {
        if (!this._guests?.has(guest)) return;
        Gio.bus_unwatch_name(this._guests.get(guest));
        this._guests.delete(guest);
        this._sync();
    }

    _tell(alive) {
        this._door.emit_signal('Ready', new GLib.Variant('(bd)', [alive, this._share()]));
    }

    // Bagian layar utama yang dipesan panelnya saat tampil.
    _share() {
        const layout = Main.layoutManager;
        return layout.primaryMonitor && this._struts && this._isFree() ? layout.panelBox.height / layout.primaryMonitor.height : 0;
    }

    // Panelnya masih di tempat asalnya, tidak sedang dipakai ekstensi lain.
    _isFree() {
        const layout = Main.layoutManager;
        return layout.panelBox.get_parent() === layout.uiGroup && Main.panel.get_parent() === layout.panelBox;
    }

    // Pindah induk selalu dua langkah: dilepas, lalu dipasang. Yang dilihat hanya hasil akhirnya.
    _later() {
        this._idle ||= GLib.idle_add(GLib.PRIORITY_DEFAULT, () => {
            this._idle = 0;
            if (this._guests.size > 0 && this._hidden !== this._isFree()) {
                this._sync();
                this._tell(true);
            }
            return GLib.SOURCE_REMOVE;
        });
    }

    _sync() {
        const layout = Main.layoutManager, box = layout.panelBox, free = this._isFree(), hide = this._guests.size > 0 && free;
        if (hide === this._hidden) return;
        this._hidden = hide;
        // Ruang panel dilepas, supaya bar KCG Notch naik ke tepi layar. Panel yang sudah diambil ekstensi lain dibiarkan seperti adanya.
        if (free) {
            if (hide) this._struts = layout._trackedActors?.find(t => t.actor === box)?.affectsStruts ?? true;
            layout.untrackChrome(box);
            layout.trackChrome(box, {affectsStruts: !hide && this._struts, trackFullscreen: true});
        }
        this._follow(hide);
        this._draw();
    }

    _follow(on) {
        const mouse = global.backend.get_cursor_tracker?.() ?? Meta.CursorTracker.get_for_display(global.display); // yang kedua untuk GNOME lama
        if (this._wait) GLib.source_remove(this._wait);
        this._wait = 0;
        if (!on) {
            mouse.disconnectObject(this);
            mouse.untrack_position?.();
            return;
        }
        mouse.track_position?.();
        // Paling sering 20 kali per detik, dan tidak ada yang bekerja selama mouse diam.
        mouse.connectObject('position-invalidated', () => {
            this._wait ||= GLib.timeout_add(GLib.PRIORITY_DEFAULT, 50, () => {
                this._wait = 0;
                this._point();
                return GLib.SOURCE_REMOVE;
            });
        }, this);
        this._near = true; // letak yang pertama selalu dikabarkan
        this._point();
    }

    // Di Wayland KCG Notch hanya melihat mouse di atas jendela X11, jadi bar yang sembunyi otomatis tidak tahu kapan harus muncul.
    // Yang dikirim hanya letak mouse di dekat tepi atas dan saat ia meninggalkannya, dan hanya ke KCG Notch.
    _point() {
        const [x, y] = global.get_pointer();
        const at = Main.layoutManager.monitors.find(m => x >= m.x && x < m.x + m.width && y >= m.y && y < m.y + m.height);
        const near = at !== undefined && y - at.y < at.height / 10;
        if (!near && !this._near) return;
        this._near = near;
        const where = new GLib.Variant('(bdd)', [near, x / global.screen_width, y / global.screen_height]);
        for (const guest of this._guests.keys()) Gio.DBus.session.emit_signal(guest, PATH, NAME, 'Pointer', where);
    }

    // Dikecilkan, bukan disembunyikan: notifikasi GNOME ikut naik ke tepi layar bila panelnya tidak terlihat,
    // dan menu cepat (Super+S) serta kalender (Super+V) hanya mau terbuka dari panel yang ada.
    _draw() {
        const layout = Main.layoutManager, box = layout.panelBox;
        box.scale_y = this._hidden && !Main.overview.visible && !Main.sessionMode.isLocked ? 0 : 1;
        // Ruang panel sudah dilepas, jadi kolom cari di ikhtisar diturunkan sendiri bila bar KCG Notch tidak memesan tempat yang sama.
        const top = layout.primaryMonitor ? layout.getWorkAreaForMonitor(layout.primaryIndex).y - layout.primaryMonitor.y : 0;
        const gap = this._hidden && Main.overview.visible ? Math.max(0, box.height - top) : 0, search = Main.overview.searchEntry?.get_parent();
        if (!search || !gap && !this._lowered) return;
        // Ekstensi lain juga mengatur gayanya; kembalikan persis seperti semula.
        this._lowered ??= {style: search.get_style()};
        search.set_style(gap ? `margin-top: ${Math.round(gap / St.ThemeContext.get_for_stage(global.stage).scale_factor)}px; ${this._lowered.style ?? ''}` : this._lowered.style);
        if (!gap) this._lowered = null;
    }
}
