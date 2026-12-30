# WiFi Switcher 1.2.0

Rilis: 30 Desember 2026. Target: Windows 10/11 x64, runtime .NET 8.0.34 sudah disertakan.

## Perubahan

- Widget di sisi kiri/kanan menjadi kapsul vertikal. Panel profil tersusun satu kolom ke bawah dan panah mengarah ke dalam layar. Posisi tengah-atas tetap horizontal.
- Orientasi menyesuaikan posisi setelah widget digeser dan dipulihkan saat aplikasi dibuka kembali, dengan format konfigurasi lama tetap kompatibel.
- Tombol Alihkan memakai baris tersendiri pada panel samping; Pengaturan dan Perbarui tetap terlihat, termasuk ketika belum ada profil atau daftar perlu digulir.
- Perbaikan Pin: ketika **Pin ✓** aktif, status native selalu-di-atas dipulihkan tanpa mengambil fokus dari aplikasi aktif. Posisi atas, kiri dan kanan serta opacity berbeda diuji.
- Jendela yang diminimalkan kini dipulihkan ketika dibuka dari tray. Pin OFF dan tindakan sembunyikan yang dipilih sendiri tetap dihormati.
- Perbaikan transisi buka/tutup panel agar perubahan layout tidak terputus oleh peristiwa deaktivasi sementara.
- Perilaku konfirmasi profil, status koneksi terverifikasi, Auto Switch, Jeda/Lanjut, hotkey, tray dan startup opsional tetap tersedia. Auto Switch tetap OFF secara default.

## Unduh dan perbarui

- [Installer Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.2.0/WiFiSwitcher-1.2.0-Setup-x64.exe)
- [ZIP portable Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.2.0/WiFiSwitcher-1.2.0-win-x64-portable.zip)
- [SHA256SUMS.txt](https://github.com/fm-dev/swithcwifi/releases/download/v1.2.0/SHA256SUMS.txt)

Tutup versi lama melalui tray → **Keluar** sebelum menjalankan installer atau executable baru. Installer bekerja per pengguna tanpa hak administrator. Pengaturan lama tetap digunakan dan tidak dihapus oleh uninstaller. Paket portable menyertakan executable, panduan dan lisensi runtime.

## Verifikasi dan batasan

Build Release dengan warning sebagai error serta 119 tes lulus; dua tes Native WLAN opt-in dilewati. Tes mencakup orientasi vertikal/horizontal, pemulihan posisi, kontrol panel samping, pemulihan native topmost tanpa mencuri fokus, tray saat diminimalkan, Pin OFF dan sembunyikan manual, serta regresi koneksi, Auto Switch dan DPI 150%. Paket ZIP diekstrak ulang dan executable dibandingkan dengan hasil publish.

Perpindahan WiFi nyata, drag lintas monitor fisik dan fullscreen eksklusif belum diuji. Pergantian WiFi berlaku untuk seluruh komputer dan dapat memutus koneksi SQL, VPN, API atau download. Paket belum ditandatangani digital. Installer tidak mengubah koneksi WiFi atau mengaktifkan startup/Auto Switch.
