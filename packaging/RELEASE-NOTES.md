# WiFi Switcher 1.1.0

Rilis: 30 Desember 2026. Target: Windows 10/11 x64, runtime .NET 8.0.34 sudah disertakan.

## Perubahan

- UI gelap baru dengan kapsul ringkas, kartu profil bernomor, aksen mint, dan baris Auto Switch.
- Widget dapat digeser melalui nama WiFi atau judul panel. Klik kanan → **Posisi widget** menyediakan **Kiri tengah**, **Tengah atas**, dan **Kanan tengah**. Posisi disimpan saat aplikasi ditutup.
- Panel dibuka melalui panah; kursor yang sekadar lewat tidak membuka panel. Escape atau berpindah aplikasi meringkas panel. Widget tidak mengambil fokus saat mulai tampil dan tidak masuk daftar Alt+Tab.
- Memilih kartu menampilkan **Dipilih**. Tekan **Alihkan ke …** untuk menghubungkan. Label **Terhubung** dan titik mint hanya tampil setelah konfirmasi Windows. Pintasan jaringan tetap langsung menghubungkan profil.
- Auto Switch menampilkan aplikasi dan profil target; kontrol **Jeda/Lanjut** tetap tersedia. Auto Switch tetap OFF secara default.
- Keadaan tanpa profil menyediakan tombol **Tambah profil**. Daftar panjang tetap dapat digulir.
- Perbaikan ukuran tombol pada skala Windows 150%, gambar ulang dan bingkai fokus toggle, serta area jendela saat kembali menjadi kapsul.
- Preferensi, nomor WiFi, aturan aplikasi, hotkey, tray, startup opsional dan perbaikan dialog dari v1.0.0 tetap didukung.

## Unduh dan perbarui

- [Installer Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.1.0/WiFiSwitcher-1.1.0-Setup-x64.exe)
- [ZIP portable Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.1.0/WiFiSwitcher-1.1.0-win-x64-portable.zip)
- [SHA256SUMS.txt](https://github.com/fm-dev/swithcwifi/releases/download/v1.1.0/SHA256SUMS.txt)

Tutup versi lama melalui tray → **Keluar** sebelum menjalankan installer atau executable baru. Installer bekerja per pengguna tanpa hak administrator. Pengaturan lama tetap digunakan dan tidak dihapus oleh uninstaller. Paket portable menyertakan executable, panduan dan lisensi runtime.

## Verifikasi dan batasan

Build Release dengan warning sebagai error serta 104 tes lulus; dua tes Native WLAN opt-in dilewati. Tes mencakup pemilihan/konfirmasi profil, kegagalan koneksi, Auto Switch, DPI 150%, toggle fokus, posisi tersimpan, pergantian aplikasi dan ukuran jendela kapsul. Paket ZIP diekstrak ulang dan executable dibandingkan dengan hasil publish.

Perpindahan WiFi nyata dan drag lintas monitor fisik belum diuji. Pergantian WiFi berlaku untuk seluruh komputer dan dapat memutus koneksi SQL, VPN, API atau download. Paket belum ditandatangani digital. Installer tidak mengubah koneksi WiFi atau mengaktifkan startup/Auto Switch.
