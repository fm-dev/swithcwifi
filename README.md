# WiFi Switcher

Aplikasi desktop Windows ringan untuk berpindah antara profil WiFi yang **sudah tersimpan di Windows**. Dibangun dengan C# / WinForms / .NET 8 dan Native WLAN API, tanpa backend, database, telemetry, atau penyimpanan password.

Logo sinyal WiFi dengan panah perpindahan berwarna mint dipakai pada header widget, Pengaturan, taskbar, system tray, dan ikon executable. Aset asli serta ikon Windows berbagai ukuran tersedia di `src/WiFiSwitcher/Assets/`; semuanya sudah ditanam dalam aplikasi hasil publish.

## Release 1.0.0

- [Installer Windows x64](https://github.com/fm-dev/swithcwifi/releases/download/v1.0.0/WiFiSwitcher-1.0.0-Setup-x64.exe) (sekitar 45 MiB).
- [ZIP portable](https://github.com/fm-dev/swithcwifi/releases/download/v1.0.0/WiFiSwitcher-1.0.0-win-x64-portable.zip) (sekitar 63 MiB).
- [Catatan rilis](https://github.com/fm-dev/swithcwifi/releases/tag/v1.0.0) dan [SHA-256](https://github.com/fm-dev/swithcwifi/releases/download/v1.0.0/SHA256SUMS.txt).

Hasil build lokal berada di `artifacts/releases/1.0.0/`.

Tutup versi lama melalui **tray → Keluar**, lalu jalankan installer. Instalasi default di `%LocalAppData%\Programs\WiFiSwitcher`, untuk pengguna saat ini tanpa permintaan hak administrator. Installer membuat shortcut Start Menu, menyediakan shortcut desktop opsional, dan mendaftarkan uninstaller pada Windows Settings → Apps. Pengaturan tetap tersimpan saat uninstall. Installer tidak mengaktifkan startup atau Auto Switch, dan aplikasi hanya dijalankan pada akhir setup jika pengguna memilihnya.

Untuk portable, ekstrak ZIP lalu jalankan `WiFiSwitcher.exe`. Kedua paket sudah menyertakan runtime .NET. Paket belum ditandatangani digital.

Pipeline release dapat diulang dengan `.\packaging\build-release.cmd`; prasyarat dan verifikasi paket dijelaskan di [packaging/README.md](packaging/README.md).

## Menjalankan

Executable mandiri tersedia setelah publish di `artifacts/win-x64/WiFiSwitcher.exe`. Buka executable tersebut di Windows x64; instalasi .NET dan hak administrator tidak diperlukan. Ukuran sekitar 155 MiB karena runtime Windows Desktop ikut dikemas.

1. Buka **Pengaturan** dan pilih adapter WiFi.
2. Centang profil yang ingin digunakan, isi nomor unik positif dan nama tampilannya, lalu **Simpan**.
3. Klik tombol bernomor untuk menghubungkan profil tersebut. **Switch** memilih profil aktif berikutnya berdasarkan urutan nomor, lalu kembali ke awal.
4. Geser widget melalui judulnya. **Pin** mengatur Selalu di atas. **−** menyembunyikan ke tray, dan **×** menutup aplikasi.

Pengaturan dan pemilih aplikasi mengikuti status Selalu di atas. Saat dialog masih terbuka, membuka aplikasi melalui tray atau pintasan tampil/sembunyi mengembalikan dialog yang sedang menunggu pilihan.

Profil yang dihapus dari Windows tetap terlihat sebagai **Tidak tersedia** di Pengaturan, tetapi tidak muncul pada widget. **Muat ulang profil** mempertahankan nomor, label, dan pilihan sebelumnya. Nomor profil nonaktif tetap disimpan; ketika diaktifkan kembali, nomor yang bentrok otomatis diganti dengan nomor kosong pertama. Nomor berlaku unik di seluruh profil aktif pada semua adapter, sedangkan widget hanya menggunakan adapter terpilih.

Status hijau dan sorotan tombol hanya diberikan setelah Windows mengonfirmasi **adapter dan nama profil yang benar**. SSID aktual ditampilkan terpisah dari nama profil dan label. Permintaan koneksi yang diterima Windows belum dianggap berhasil. Waktu verifikasi maksimal 20 detik; kegagalan menampilkan kondisi aktual, tanpa otomatis mencoba profil lain. Pesan panjang dapat dibaca melalui tooltip. Klik **Perbarui** untuk menghapus pesan kegagalan dan membaca kondisi terbaru.

Jika beberapa adapter tersedia, pilih satu secara eksplisit. Identitas adapter kosong dari konfigurasi lama hanya diselesaikan otomatis jika tepat satu adapter tersedia. Profil pada adapter berbeda tetap memiliki identitas terpisah walaupun namanya sama.

## Auto Switch berdasarkan aplikasi aktif

Fitur ini **OFF secara default**, tanpa aturan bawaan. Untuk menggunakannya:

1. Aktifkan profil WiFi yang diperlukan pada tab **Profil WiFi**.
2. Buka **Pengaturan → Aturan aplikasi → Aplikasi berjalan…**. Pilih aplikasi dari jendela yang terlihat; tombol **Refresh aplikasi** memuat ulang daftar. Gunakan **Browse .exe…** untuk aplikasi yang belum berjalan.
3. Pilih **Target WiFi**, edit nama tampilan bila perlu, lalu centang **Aktif** pada aturan tersebut. Aturan baru belum aktif sampai dicentang. Gunakan **Hapus aturan** untuk menghapus atau mengganti executable.
4. Centang **Aktifkan Auto Switch**, simpan, lalu baca konfirmasi awal. Toggle pada widget juga bisa mengaktifkan/menonaktifkan fitur setelah aturan disimpan.
5. Gunakan **Pause/Resume** pada widget. Klik nomor WiFi, tombol **Switch**, atau pintasan jaringan menjeda otomatisasi sampai Resume. Jeda ini berlaku selama sesi aplikasi; memulai ulang aplikasi memakai preferensi ON/OFF yang disimpan.

Misalnya, buat sendiri aturan executable SSMS menuju profil Development dan Edge menuju profil Internet. Mapping menyimpan identitas adapter/profil, sehingga mengganti nomor atau label WiFi tidak mengubah target aturan. Profil yang dihapus atau dinonaktifkan ditandai tidak tersedia dan tidak dijalankan; aturan tidak otomatis diarahkan ke WiFi lain.

Auto Switch menunggu fokus stabil **1.500 ms**, dengan interval minimal **10 detik** antarpermintaan otomatis. Keduanya dapat diubah di tab Aturan aplikasi (250–30.000 ms dan 1–600 detik). Fokus yang berubah selama cooldown hanya menyisakan target terbaru, yang diperiksa ulang sebelum koneksi. Tab browser, judul dokumen, aplikasi latar belakang, dialog sistem, shell Windows dan jendela WiFi Switcher tidak memicu perpindahan. Aplikasi yang belum dipetakan mempertahankan WiFi saat ini.

Status widget: **Off**, **Monitoring**, **Connecting**, **Paused**, atau **Error**. Seluruh perpindahan memakai koordinator yang sama. Jika koneksi otomatis sudah dikirim ke Windows, pilihan manual menunggu hasil verifikasi/batas waktunya; dari beberapa klik manual yang menunggu, hanya pilihan terbaru dijalankan. Setelah kegagalan tidak ada retry berulang; diperlukan perubahan fokus yang baru atau tindakan pengguna seperti Resume.

**Pergantian WiFi berlaku untuk seluruh komputer.** Query/transaksi SQL, VPN, API dan download dapat terputus. Aplikasi tidak mengetahui aktivitas penting di latar belakang; gunakan Pause sebelum pekerjaan tersebut. Deteksi hanya membaca identitas executable/proses dan metadata nama aplikasi, tanpa membaca isi jendela, query SQL, URL, screenshot atau ketikan. Path executable menjadi pilihan utama; jika path tidak dapat dibaca, pencocokan nama proses hanya tersedia setelah pengguna menyetujui peringatannya.

## Pengaturan tambahan

- **Selalu di atas**, opacity 35–100%, dan interval pembaruan 1–60 detik.
- Tray: tampilkan/sembunyikan, Pengaturan, dan Keluar.
- Satu instance per pengguna dan sesi Windows.
- **Jalankan saat masuk Windows** menambahkan entri `WiFiSwitcher` di `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, hanya ketika opsi disimpan. Nonaktifkan opsi tersebut sebelum memindahkan/menghapus executable. Jalankan executable hasil publish untuk menggunakan opsi startup.
- Pintasan global opsional, nonaktif secara default. Konflik dilaporkan dan semua pendaftaran milik aplikasi dilepas saat keluar.

| Pintasan | Tindakan |
| --- | --- |
| Ctrl + Alt + 1–9 | Hubungkan profil dengan nomor tersebut pada adapter terpilih |
| Ctrl + Alt + W | Switch ke profil berikutnya |
| Ctrl + Alt + H | Tampilkan/sembunyikan widget |

Tombol widget mendukung nomor lebih besar dari 9. Pintasan tidak memulai permintaan baru selama perpindahan manual berlangsung atau Pengaturan terbuka. Saat koneksi otomatis berlangsung, pintasan jaringan dapat meminta override manual dan menjeda otomatisasi.

## Penyimpanan

Konfigurasi per pengguna: `%LocalAppData%\WiFiSwitcher\settings.json`.

JSON menyimpan nomor, label, identitas profil/adapter, preferensi widget, posisi terakhir, dan bagian `autoSwitch` berisi aturan aplikasi serta waktu fokus/cooldown. Konfigurasi lama tanpa bagian tersebut tetap dimuat dengan semua nilai sebelumnya dipertahankan dan otomatisasi OFF. Penyimpanan menggunakan file sementara dan penggantian atomik. JSON rusak atau tidak valid disalin ke `settings.json.invalid-<waktu>-<id>.json` sebelum memakai nilai default; file asli baru diganti saat pengaturan selanjutnya disimpan. Password tetap dikelola oleh Windows, dan aplikasi tidak membaca atau mengekspor isi kredensial profil.

## Build dan tes

Prasyarat pengembangan: Windows x64 dan .NET 8 SDK dengan Windows Desktop Runtime 8. SDK lebih baru dapat membangun target ini bila paket targeting .NET 8 tersedia, tetapi menjalankan tes tetap memerlukan runtime .NET 8. `NuGet.Config` membatasi sumber paket proyek ke nuget.org. Aplikasi utama tidak menggunakan paket pihak ketiga; xUnit hanya dipakai oleh proyek tes.

```powershell
dotnet restore WiFiSwitcher.sln
dotnet build WiFiSwitcher.sln -c Release --no-restore
dotnet test WiFiSwitcher.sln -c Release --no-restore
dotnet run --project src/WiFiSwitcher/WiFiSwitcher.csproj
```

Tes switching memakai adapter, monitor aplikasi dan jam palsu tanpa mengganti jaringan. Tes WinForms menjalankan UI sesaat pada thread STA, menguji validasi, sorotan koneksi terverifikasi, profil hilang, tombol nonaktif, posisi layar, banyak profil, editor aturan aplikasi dan override manual ketika koneksi otomatis berlangsung. Smoke test Win32 hanya membaca identitas aplikasi berjendela serta memeriksa bahwa jendela aplikasi sendiri diabaikan. Tangkapan tampilan ditulis ke `artifacts/screenshots/`. Penskalaan simulasi dan monitor palsu bukan pengganti uji monitor/DPI fisik atau perpindahan SSMS/Edge dengan WiFi nyata.

Pemeriksaan Native WLAN berikut **hanya membaca** adapter, profil, dan status Windows, tanpa menghubungkan atau memutus WiFi. Izin Windows yang sesuai diperlukan.

```powershell
$env:WIFI_SWITCHER_NATIVE_SMOKE = '1'
dotnet test WiFiSwitcher.sln -c Release --filter 'Category=NativeIntegration' --logger 'console;verbosity=normal'
Remove-Item Env:\WIFI_SWITCHER_NATIVE_SMOKE
```

Publish executable mandiri satu file:

```powershell
dotnet publish src/WiFiSwitcher/WiFiSwitcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o artifacts/win-x64
```

Runtime native diekstrak oleh .NET saat peluncuran. Hasil publish hanya berisi `WiFiSwitcher.exe`; executable belum ditandatangani secara digital.

## Struktur

```text
WiFiSwitcher.sln
src/WiFiSwitcher/
  Forms/                  Widget dan editor pengaturan
  Controls/               Tombol jaringan, indikator koneksi, tema
  Models/                 Profil, assignment, status, pengaturan
  Interfaces/             Kontrak layanan dan adapter
  Services/               Validasi, switching, JSON, hotkey, startup
  Infrastructure/NativeWifi/  P/Invoke Native WLAN dan pelepasan resource
  Infrastructure/Windows/ Foreground monitor Win32 dan discovery aplikasi
  Helpers/                Drag dan pemulihan posisi ke layar terlihat
tests/WiFiSwitcher.Tests/  Tes logika, konfigurasi, UI dan integrasi baca-saja
```

Forms memakai layanan untuk koneksi. `SwitchingCoordinator` menserialkan permintaan dengan semaphore; override manual menunggu dan menekan permintaan manual lama yang belum dijalankan. `AutoSwitchCoordinator` mengelola debounce/cooldown dan memeriksa ulang fokus serta target sebelum permintaan native dikirim. `WiFiService` memverifikasi adapter/profil aktual dengan polling dan batas waktu; adapter native menjalankan panggilan WLAN di thread pool dengan handle serta buffer yang selalu dilepas. Pembaruan status WiFi berlangsung setiap 3 detik secara default, tanpa polling tumpang tindih dan tanpa mengambil fokus. Foreground aplikasi diperiksa setiap 250 ms hanya ketika Auto Switch aktif dan tidak dijeda. Semua pembaruan kontrol berjalan pada thread UI. Panggilan native Windows yang sudah masuk tidak dapat dibatalkan di tengah panggilan; pembatalan diperiksa di antara operasi.

## Izin dan batasan Windows

- **Access denied (Windows 5)** saat membaca koneksi: periksa **Settings → Privacy & security → Location**, termasuk izin lokasi untuk aplikasi desktop, serta kebijakan organisasi. Aplikasi menampilkan error dan tidak mengubah kebijakan/izin tersebut. Sandbox pengembangan juga dapat membatasi akses: tes di dalam sandbox ditolak, sedangkan tes baca-saja di luar sandbox berhasil membaca 1 adapter, 13 profil, dan status `Connected` tanpa mengubah izin Windows.
- Layanan **WLAN AutoConfig** harus berjalan, adapter aktif, dan mode pesawat nonaktif.
- Profil dan kredensial harus sudah disimpan di Windows. Aplikasi tidak membuat profil atau mengubah prioritas/kebijakan jaringan.
- Terhubung ke SSID tidak menjamin akses internet, VPN, atau layanan internal. Satu adapter tidak menyediakan dua koneksi SSID independen sekaligus.
- Pergantian WiFi dapat memutus koneksi database/API/VPN. Lakukan pengujian jaringan nyata pada waktu yang sesuai dan hanya pada jaringan yang diizinkan.
- Selalu di atas berlaku pada desktop biasa; secure desktop dan aplikasi layar penuh eksklusif dapat memiliki perilaku berbeda.

Perilaku izin mengikuti [dokumentasi Microsoft tentang akses WiFi dan lokasi](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes). Konfirmasi koneksi diperlukan karena [WlanConnect kembali sebelum koneksi selesai](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanconnect).

Lihat `VERIFICATION.md` untuk hasil pemeriksaan dan daftar pengujian perangkat nyata yang masih diperlukan.
