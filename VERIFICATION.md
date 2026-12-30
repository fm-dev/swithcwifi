# Hasil verifikasi — 30 Desember 2026

## Release 1.2.0

Pembaruan ini menambahkan kapsul vertikal di sisi kiri/kanan, panel profil satu kolom, perpindahan kembali ke orientasi horizontal, dan pemulihan orientasi dari koordinat tersimpan. Pemulihan native topmost berjalan saat Pin aktif tanpa mengaktifkan widget; tray memulihkan jendela yang diminimalkan. Pin OFF dan hide manual tetap dihormati.

- Pipeline release: `packaging/build-release.cmd`, build Release dengan `-warnaserror`, publish mandiri .NET 8.0.34, installer NSIS dan ZIP portable.
- **119 tes lulus, 2 Native WLAN opt-in dilewati**. Hasil pipeline terbaru ditulis ke `artifacts/test-results/release-unit-ui.trx`; hasil pengembangan ada di `vertical-widget-ui.trx` dan `top-layer-ui.trx` pada folder yang sama.
- Regresi orientasi mencakup sisi kiri/kanan dengan 0, 3 dan 13 profil, posisi monitor negatif, tombol tanpa teks terpotong, konfirmasi profil, dan perpindahan orientasi saat digeser.
- Tes layer menurunkan jendela secara native lalu memastikan flag topmost dan urutan jendela pulih tanpa perubahan foreground. Posisi atas/kiri/kanan dengan opacity 100%, 95% dan 65% diperiksa.
- Pemulihan tray dari keadaan minimized, hide manual dan Pin OFF diperiksa. Perubahan layout dilindungi dari deaktivasi sementara saat transisi panel.
- Paket berada di `artifacts/releases/1.2.0/`, executable di `artifacts/release-publish/1.2.0/`. ZIP diekstrak kembali, executable dibandingkan dengan hasil publish dan SHA-256 disertakan.

Perpindahan WiFi nyata, drag lintas monitor fisik, fullscreen eksklusif, dan instalasi/uninstall pada perangkat lain belum diuji untuk versi ini. Installer tetap memakai script yang sama. Paket belum ditandatangani digital.

## Release 1.1.0

Widget terbaru menggunakan panel sesuai referensi desain, kartu dengan konfirmasi manual, kapsul ringkas tanpa area panel tambahan, drag bebas, posisi cepat kiri-tengah/tengah-atas/kanan-tengah, serta posisi tersimpan. Panel hanya dibuka lewat panah dan diringkas saat berpindah aplikasi. Widget tidak mengambil fokus saat tampil dan tidak masuk Alt+Tab.

- Pipeline `packaging/build-release.cmd`: restore, build Release dengan `-warnaserror`, tes, publish mandiri, NSIS, ZIP portable dan verifikasi ulang isi ZIP.
- Build: **0 warning, 0 error**. Tes: **104 lulus, 2 Native WLAN opt-in dilewati**. Hasil mesin: `artifacts/test-results/release-unit-ui.trx`.
- Tes UI memakai mode DPI yang sama dengan aplikasi dan memeriksa skala layar 150%, label tombol, tiga kartu sejajar, state Dipilih/Terhubung, kegagalan koneksi, toggle fokus ON/OFF, keadaan tanpa profil dan dialog Pengaturan.
- Posisi cepat, penyimpanan/pemulihan koordinat, batas layar dengan origin negatif, posisi saat panel diperluas, kursor yang lewat dan perpindahan aplikasi diperiksa. Ukuran HWND/client setelah kapsul diringkas dibandingkan dengan tinggi header untuk memastikan tidak ada area jendela tambahan di bawahnya.
- Installer dan ZIP portable: `artifacts/releases/1.1.0/`. Executable rilis: `artifacts/release-publish/1.1.0/WiFiSwitcher.exe`. Runtime .NET 8.0.34 disertakan.
- Paket ZIP diekstrak ulang dan executable dibandingkan byte per byte dengan hasil publish. SHA-256 tersedia bersama paket.

Tidak ada pengujian yang mengganti WiFi nyata. Drag lintas monitor fisik dan instalasi/uninstall pada perangkat lain belum diuji untuk versi ini. Script installer tidak berubah dari v1.0.0; hasil smoke test terdahulu tetap dicatat di bawah. Paket belum ditandatangani digital.

## Arsip verifikasi — 29 Desember 2026

Implementasi mencakup MVP, tray, hotkey opsional, startup per pengguna, satu instance, opacity, logo, dan Auto Switch berdasarkan aplikasi aktif (Phase 2B). Source tersedia di `WiFiSwitcher.sln`. Paket Release 1.0.0 ada di `artifacts/releases/1.0.0/`; executable rilis mandiri ada di `artifacts/release-publish/1.0.0/WiFiSwitcher.exe`. Output pengembangan sebelumnya tetap tersedia di `artifacts/win-x64/`.

## Pemeriksaan yang lulus

| Pemeriksaan | Hasil |
| --- | --- |
| Restore paket | Berhasil dari nuget.org |
| Build Release dengan `-warnaserror` | 0 warning, 0 error |
| Tes logika, Auto Switch, konfigurasi, ABI native, dan UI WinForms | 80 lulus pada .NET 8.0.34; 2 tes WLAN opt-in dilewati |
| Native WLAN baca adapter/profil, di luar sandbox | Run sebelumnya lulus: 1 adapter, 13 profil tersimpan; tidak diulang untuk pembaruan ini |
| Native WLAN baca status koneksi, di luar sandbox | Run sebelumnya lulus: `Connected`; tidak diulang untuk pembaruan ini |
| Publish `win-x64`, self-contained, single-file | Berhasil, hanya `WiFiSwitcher.exe` (162.085.912 byte, sekitar 155 MiB) |
| Peluncuran executable tahap Auto Switch, di luar sandbox | Jendela `WiFi Switcher` ditemukan; ditutup normal, exit code 0, Auto Switch OFF; sebelum perbaikan dialog |
| Tinjauan visual tangkapan UI | Widget, status Auto Paused, editor aturan, profil banyak, label panjang dan penskalaan simulasi |

Run terbaru: **80 tes lulus, 2 tes Native WLAN dilewati, 0 gagal**. Semua tes switching memakai adapter palsu. Smoke test foreground hanya membaca identitas proses/executable dan memeriksa bahwa jendela proses aplikasi sendiri diabaikan. Dua tes Native WLAN yang lulus pada tahap sebelumnya tetap tersedia sebagai arsip; tidak dihitung sebagai tes baru pada pembaruan ini. Tidak ada pengujian yang mengganti WiFi nyata.

Hasil mesin tersimpan dalam:

- `artifacts/test-results/unit-ui.trx`: 35 lulus, 2 tes native dilewati.
- `artifacts/test-results/native-readonly.trx`: 2 tes native lulus.
- `artifacts/test-results/autoswitch-unit-ui.trx`: tahap Auto Switch, 78 lulus dan 2 tes native dilewati.
- `artifacts/test-results/dialog-unit-ui.trx`: hasil terbaru, 80 lulus dan 2 tes native dilewati.
- `artifacts/test-results/release-unit-ui.trx`: build Release 1.0.0, 80 lulus dan 2 tes native dilewati.
- `artifacts/test-results/release-installer-smoke.json`: hasil smoke test installer/uninstaller.
- `artifacts/screenshots/widget-many-profiles.png`, `widget-empty.png`, `widget-scaled.png`, dan `settings.png`.
- `artifacts/screenshots/widget-auto-paused.png` dan `settings-application-rules.png`.

SDK yang tersedia adalah .NET 11.0.100, tanpa runtime .NET 8 yang terpasang global. Target aplikasi tetap `net8.0-windows`. Pemeriksaan akhir memakai runtime .NET 8.0.34 yang dirakit lokal dari paket runtime hasil publish pada `artifacts/runtime`, dengan test host diarahkan ke lokasi tersebut. Tes awal juga sempat lulus dengan roll-forward .NET 10; hasil akhir di atas memakai .NET 8 sesungguhnya.

Perintah verifikasi standar untuk mesin dengan .NET 8 SDK/Windows Desktop Runtime terpasang ada di README. Untuk mengulang tes pada lingkungan pengembangan ini setelah build:

```powershell
$env:VSTEST_DOTNET_ROOT_PATH = Join-Path $PWD 'artifacts\runtime'
$env:VSTEST_DOTNET_ROOT_ARCHITECTURE = 'X64'
$env:WIFI_SWITCHER_NATIVE_SMOKE = '0'
dotnet exec 'C:\Program Files\dotnet\sdk\11.0.100\vstest.console.dll' tests/WiFiSwitcher.Tests/bin/Release/net8.0-windows/WiFiSwitcher.Tests.dll /Settings:artifacts/test.runsettings
```

Pemeriksaan Native WLAN pertama di dalam sandbox menghasilkan `Access denied (Windows 5)` pada pembacaan koneksi. Pengulangan baca-saja di luar sandbox lulus tanpa mengganti jaringan, mengaktifkan izin lokasi, mengubah kebijakan organisasi, atau menjalankan aplikasi sebagai administrator. Pembatasan sandbox harus dibedakan dari izin Windows saat mendiagnosis error serupa.

## Pembaruan logo dan ikon

- Logo baru dipasang pada header widget, Pengaturan, ikon jendela/taskbar, tray, dan resource ikon executable.
- Build Release dengan `-warnaserror`: 0 warning, 0 error.
- Tes setelah integrasi logo: 35 lulus, 2 tes native dilewati (`artifacts/test-results/branding-unit-ui.trx`).
- Setelah perataan judul widget diperbaiki, 5 tes UI/ABI dijalankan ulang dan lulus (`artifacts/test-results/branding-ui-final.trx`).
- Tangkapan widget dan Pengaturan diperiksa; logo terlihat dan kontrol tetap berada dalam jendela.
- Kesembilan frame ICO (16–256 px) diperiksa dimensi PNG dan transparansi sudutnya. Ikon juga berhasil diekstrak dari executable hasil publish (`artifacts/screenshots/exe-icon.png`).
- Aset branding tetap tertanam pada executable terbaru. Hasil publish dan peluncuran terbaru dicatat pada tabel di atas.

## Auto Switch berdasarkan aplikasi aktif

- Aturan aplikasi dapat ditambahkan dari discovery jendela yang terlihat atau executable pilihan pengguna; nama, target dan status aktif dapat diedit, serta aturan dapat dihapus. Pencocokan path menjadi default; fallback nama proses memerlukan konfirmasi tersendiri.
- Default Auto Switch OFF dan tidak ada aturan bawaan. Konfigurasi lama tanpa `autoSwitch` tetap memuat preferensi/assignment sebelumnya. Pengaktifan pertama meminta pengakuan dampak koneksi; konfigurasi impor yang belum mengakuinya tidak otomatis diaktifkan.
- Monitor Win32 memakai polling 250 ms di thread UI. Shell, dialog, tool windows, aplikasi diminimalkan, dan jendela proses sendiri diabaikan. Nama tampilan berasal dari metadata executable, tanpa membaca isi jendela atau dokumen.
- Tes memakai monitor/jam/adapter palsu untuk memverifikasi dwell 1.500 ms, cooldown 10 detik, fokus cepat, target terbaru, pengecekan ulang sebelum native request, tab aplikasi yang sama, dan koneksi yang sudah sesuai.
- Manual override diuji sebelum native request maupun saat koneksi otomatis berlangsung. Otomatisasi dijeda; koneksi yang sudah dikirim diselesaikan dahulu dan hanya target manual terbaru yang menunggu dijalankan.
- Target yang dinonaktifkan/dihapus tidak dijalankan, nomor WiFi yang berubah tetap menunjuk profil asli, adapter ambigu ditolak, kegagalan tidak memicu retry berulang, serta OFF/Pause/exit menghentikan monitoring dan menekan permintaan tertunda.
- Tes UI memakai message loop WinForms untuk interaksi otomatis/manual, memeriksa status Paused/Resume, editor aturan dan perubahan nomor. Tangkapan widget serta editor diperiksa langsung.
- Peluncuran `.exe` di dalam sandbox berhasil, tetapi penutupannya terhalang penolakan tulis ke `%LocalAppData%\\WiFiSwitcher`. Uji di luar sandbox berhasil membuka dan menutup normal (exit code 0), dengan Auto Switch tetap OFF. Tidak ada perubahan izin Windows atau jaringan.

## Perbaikan urutan dan aktivasi dialog pemilih aplikasi

- Pemilih aplikasi mengikuti `TopMost` Pengaturan. Kedua dialog tidak membuat tombol taskbar tersendiri dan tidak menyediakan tombol minimize; pemilih juga tidak menyediakan tombol maximize.
- Pembukaan ulang melalui tray/pintasan ketika Pengaturan masih terbuka mengaktifkan popup modal terakhir, serta memulihkan Pengaturan jika diminimalkan.
- Dua tes regresi menjalankan alur Pengaturan → Aplikasi berjalan → Pilih, dengan Pin OFF dan ON. Tes memeriksa kepemilikan modal, posisi pemilih di atas Pengaturan melalui urutan HWND Windows, pemulihan induk yang diminimalkan, serta keberhasilan menambahkan aplikasi pilihan.
- Build Release: 0 warning, 0 error. Seluruh 80 tes lulus; 2 tes WLAN opt-in dilewati. Executable mandiri diterbitkan ulang.
- Peluncuran executable terbaru serta interaksi Alt+Tab/tray dengan aplikasi pengguna belum diulang secara manual pada desktop pengguna.

## Release 1.0.0 dan installer

- Metadata executable dan setup mencantumkan versi 1.0.0. Build dengan `-warnaserror`: 0 warning, 0 error; 80 tes lulus dan 2 tes Native WLAN dilewati.
- Compiler NSIS 3.13 diambil dari arsip resmi dengan SHA-256 yang cocok, kemudian dipakai secara lokal tanpa instalasi tool global.
- Installer `WiFiSwitcher-1.0.0-Setup-x64.exe`: 47.189.319 byte (sekitar 45 MiB). Portable ZIP: 65.902.050 byte (sekitar 63 MiB). Keduanya belum ditandatangani digital; checksum tersedia di `SHA256SUMS.txt`.
- Pipeline `packaging/build-release.cmd` membangun, menguji, menerbitkan dan mengemas paket dengan tool Windows. Hasil publish terpisah dari executable pengembangan yang sedang dipakai, sehingga aplikasi pengguna tidak perlu ditutup selama proses build.
- ZIP berisi executable, panduan, release notes dan pemberitahuan lisensi runtime. ZIP diekstrak kembali dan executable dibandingkan byte per byte dengan hasil publish.
- Smoke test installer dilakukan di luar sandbox, ke folder uji baru di workspace dengan spasi pada nama folder. Tes menolak berjalan jika registrasi instalasi/shortcut lama sudah ada, dan tidak menjalankan aplikasi atau mengganti WiFi.
- Install dan pemasangan ulang berhasil; keenam berkas yang dipasang memiliki SHA-256 yang sama dengan sumber paket. Versi/lokasi pada Windows Apps dan quoting perintah uninstall diperiksa. Shortcut Start Menu dan uninstaller tersedia; shortcut desktop opsional tidak dibuat pada pemasangan default.
- Pembaruan saat executable uji dikunci ditolak dengan exit code 2, tanpa memaksa proses aplikasi ditutup.
- Uninstall berhasil, menghapus file aplikasi, shortcut dan registrasi Apps. Berkas pengguna lain di folder instalasi, konfigurasi pengguna serta entri startup yang sudah ada tetap utuh. Seluruh registrasi/shortcut uji telah dibersihkan.
- Interaksi wizard secara manual, pilihan shortcut desktop yang dicentang, peluncuran aplikasi terpasang, dan komputer Windows lain belum diuji. Smoke test menggunakan mode silent dan tidak menutup aplikasi pengguna yang sedang berjalan.

## Pengujian manual yang masih diperlukan

- [ ] Pilih dua profil WiFi nyata dan hubungkan keduanya melalui tombol nomor.
- [ ] Periksa cycle 1 → 2 → 3 → 1, profil nonaktif, dan jaringan aktif di luar assignment pada perangkat nyata.
- [ ] Ganti jaringan melalui Windows dan pastikan widget mengikuti status baru.
- [ ] Uji profil di luar jangkauan, adapter nonaktif, dan kegagalan koneksi nyata.
- [ ] Periksa respons UI selama koneksi nyata serta tidak ada permintaan bertumpuk.
- [ ] Uji drag, pin di atas aplikasi lain, monitor ganda, perubahan resolusi, dan perpindahan DPI fisik.
- [ ] Uji tray show/hide, hotkey, konflik hotkey, serta pelepasannya saat keluar.
- [ ] Aktifkan/nonaktifkan startup lalu periksa login Windows berikutnya.
- [ ] Jalankan ulang aplikasi setelah mengubah konfigurasi melalui UI dan periksa pemulihan posisi/preferensi pada monitor nyata.
- [ ] Uji pada komputer Windows x64 lain tanpa runtime .NET terpasang.
- [ ] Buat aturan SSMS/Edge pada jaringan yang diizinkan, pindahkan fokus sungguhan, lalu konfirmasi adapter/profil aktual secara independen.
- [ ] Uji Alt+Tab cepat, cooldown, aplikasi tanpa mapping, dialog sistem, tab browser, dan fokus widget/Pengaturan pada desktop nyata.
- [ ] Uji klik manual saat koneksi otomatis nyata berlangsung, Pause/Resume, OFF, serta aturan dengan executable yang tidak bisa dibaca.
- [ ] Uji profil target yang dihapus/dinonaktifkan dan kegagalan WiFi nyata tanpa retry otomatis berulang.

Pengujian tersebut belum diklaim lulus. Pergantian WiFi dapat memutus koneksi aktif; lakukan hanya pada jaringan yang diizinkan. Tidak ada perubahan izin atau kebijakan Windows yang dilakukan untuk menyelesaikan proyek.
