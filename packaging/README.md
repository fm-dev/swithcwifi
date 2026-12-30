# Membuat Release Windows

Versi diambil dari `Version` pada `src/WiFiSwitcher/WiFiSwitcher.csproj`. Perbarui juga panduan portable dan release notes sebelum mengganti versi.

Prasyarat: .NET SDK, Windows Desktop Runtime 8 untuk menjalankan tes, tool bawaan Windows `tar`/`certutil`, serta NSIS. Compiler NSIS dapat dipasang sendiri atau diekstrak secara lokal di `artifacts/tools/nsis-3.13`. Runtime yang dikemas pada rilis ini adalah .NET 8.0.34, dipatok pada script build agar paket dan lisensinya konsisten.

Build yang digunakan memakai [NSIS 3.13 resmi](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/nsis-3.13.zip/download). Arsip ZIP diverifikasi sebelum diekstrak menggunakan SHA-256 yang diterbitkan pada halaman tersebut:

```text
ba63dffc4410ee89193e1cb5a41989991bd77c61068da17e3156d136b7b0b3d8
```

Dari root repository:

```powershell
.\packaging\build-release.cmd
# Jika compiler berada di lokasi lain:
.\packaging\build-release.cmd 'C:\path\NSIS\makensis.exe'
```

Script menjalankan restore, build dengan warning sebagai error, tes tanpa switching nyata, publish, pembuatan installer, dan ZIP portable. Runtime lokal `artifacts/runtime` digunakan bila tersedia bersama `artifacts/test.runsettings` yang sesuai workspace. ZIP diekstrak kembali ke folder verifikasi dan executable dibandingkan byte per byte dengan hasil publish. Pipeline memakai batch Windows; tidak menjalankan file PowerShell, mengubah execution policy, atau memasang compiler secara global.

Hasil publish dibuat di `artifacts/release-publish/1.3.0`, terpisah dari executable pengembangan yang mungkin sedang digunakan. Output distribusi di `artifacts/releases/1.3.0/`:

- `WiFiSwitcher-1.3.0-Setup-x64.exe`: installer per pengguna, tanpa elevasi administrator, dengan shortcut Start Menu, shortcut desktop opsional, dan uninstaller di Windows Settings → Apps.
- `WiFiSwitcher-1.3.0-win-x64-portable.zip`: executable mandiri, panduan dan pemberitahuan lisensi runtime.
- `SHA256SUMS.txt` dan `RELEASE-NOTES.md`.

Installer dan uninstaller meminta aplikasi ditutup bila executable pada lokasi instalasi sedang digunakan. Uninstaller menghapus hanya file milik aplikasi, shortcut, entri uninstall, serta entri startup yang menunjuk executable instalasi tersebut. `%LocalAppData%\WiFiSwitcher\settings.json` dan file pengguna lain tetap disimpan.

Installer tidak menjalankan aplikasi secara otomatis tanpa pilihan pengguna. Startup Windows dan Auto Switch tidak diaktifkan oleh installer. Paket ini belum ditandatangani digital.
