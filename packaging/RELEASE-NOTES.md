# WiFi Switcher 1.3.0

Rilis: 30 Desember 2026. Target: Windows 10/11 x64, runtime .NET 8.0.34 sudah disertakan.

## Perubahan

- Tambahan **Light mode dan Dark mode** untuk widget, Pengaturan dan pemilih aplikasi. Klik kanan widget/tray → **Tema** untuk mengganti langsung, atau pilih tema di Pengaturan lalu Simpan. Pilihan tersimpan; konfigurasi lama tetap menggunakan Dark mode.
- Kapsul kiri/kanan dirampingkan menjadi 44 × 124: ikon WiFi, nomor profil terhubung, titik status dan panah. Nama SSID serta status lengkap tersedia melalui tooltip. Nomor mengikuti profil yang dikonfirmasi Windows, bukan kartu yang baru dipilih.
- Tombol **Jeda/Lanjut dihapus**. Toggle Auto Switch menjadi satu kontrol: ON untuk otomatis, OFF untuk manual. Pilihan jaringan manual membuat toggle tampil OFF selama sesi; nyalakan kembali untuk melanjutkan otomatisasi. Mematikan toggle langsung menyimpan preferensi OFF.
- Perbaikan tombol **−**: panel kembali menjadi kapsul di posisi semula, tetap terlihat di atas sesuai Pin, alih-alih menghilang ke tray. Berlaku untuk posisi atas, kiri dan kanan.
- Pilihan kartu tetap menunggu konfirmasi **Alihkan ke …**. Posisi tersimpan, Pin, hotkey, tray serta startup opsional tetap tersedia. Auto Switch tetap OFF secara default.

## Unduh dan perbarui

- [Installer Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.3.0/WiFiSwitcher-1.3.0-Setup-x64.exe)
- [ZIP portable Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.3.0/WiFiSwitcher-1.3.0-win-x64-portable.zip)
- [SHA256SUMS.txt](https://github.com/fm-dev/swithcwifi/releases/download/v1.3.0/SHA256SUMS.txt)

Tutup versi lama melalui tray → **Keluar** sebelum menjalankan installer atau executable baru. Installer bekerja per pengguna tanpa hak administrator. Pengaturan lama tetap digunakan dan tidak dihapus oleh uninstaller. Paket portable menyertakan executable, panduan dan lisensi runtime.

## Verifikasi dan batasan

Build Release dengan warning sebagai error serta 135 tes lulus; dua tes Native WLAN opt-in dilewati. Tes mencakup penyimpanan tema dan kompatibilitas konfigurasi lama, mode terang/gelap, nomor profil terverifikasi, kapsul ramping, tombol minus pada tiga posisi, toggle Auto/Manual dan pergantian manual saat otomatisasi berlangsung. Regresi posisi, topmost, tray, koneksi dan DPI 150% juga diuji. Paket ZIP diekstrak ulang dan executable dibandingkan dengan hasil publish.

Perpindahan WiFi nyata, drag lintas monitor fisik dan fullscreen eksklusif belum diuji. Pergantian WiFi berlaku untuk seluruh komputer dan dapat memutus koneksi SQL, VPN, API atau download. Paket belum ditandatangani digital. Installer tidak mengubah koneksi WiFi atau mengaktifkan startup/Auto Switch.
