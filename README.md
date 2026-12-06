# NekoBar

**NekoBar** adalah aplikasi *floating assistant bar* (Dynamic Island) native untuk Windows 10/11 yang dibangun dengan **C# + WPF**—ringan, halus (60+ FPS VSync), tanpa ketergantungan eksternal, dan dilengkapi maskot kucing.

## Fitur Utama
- **Deteksi Musik & Video Universal (Windows GSMTC)**: Otomatis mendeteksi media yang sedang diputar di Spotify, YouTube (Chrome/Edge/Firefox/Brave), VLC, dll., lengkap dengan kontrol pemutaran, progress bar, dan **Live Synced Lyrics** (LRCLIB).
- **Equalizer Spektrum Audio Asli (WASAPI Loopback + 512-pt FFT)**: Grafik musik bergerak sesuai frekuensi bass, vokal, dan treble lagu yang sedang diputar.
- **Audio Mixer Per-Aplikasi**: Mengatur volume utama (Master) maupun volume masing-masing aplikasi yang sedang berjalan.
- **Screen Time Harian**: Melacak total waktu layar dan durasi penggunaan tiap aplikasi lengkap dengan ikon aplikasinya.
- **Notifikasi & Indikator Daya**: Menampilkan notifikasi Windows beserta logo aplikasi di sebelah kiri, riwayat notifikasi, serta ikon petir hijau di kiri saat laptop sedang dicas.
- **Kustomisasi Lengkap & 6 Tema**:
  - Pilihan tema: **Modern**, **Glasses**, **Simpel**, **Terminal**, **Retro**, dan **Warm Neko**.
  - Pengaturan lokasi (Kiri/Tengah/Kanan, Atas/Bawah, anti-tabrakan taskbar, atau geser bebas lewat pegangan 6 titik), ukuran pil, radius border, *hover-to-open*, *auto-start Windows*, dan cek update otomatis via **GitHub Releases**.
- **Standalone Installer**: Termasuk wizard `NekoBarSetup.exe` (lisensi, pilih direktori tujuan, shortcut Desktop/Start Menu, dan `Uninstall.bat`).

## Struktur Proyek
```text
├── src/
│   ├── Program.cs              # Entry point, single-instance & system tray
│   ├── DynamicIslandWindow.cs  # Pil NekoBar & seluruh widget interaktif
│   ├── SettingsWindow.cs       # Jendela pengaturan bergaya Windows
│   ├── Themes.cs               # Definisi 6 tema tampilan
│   ├── MediaService.cs         # Integrasi Windows GSMTC
│   ├── LyricsService.cs        # Pengambil lirik tersinkronisasi (LRCLIB)
│   ├── AudioService.cs         # Kontrol volume Master & Per-Aplikasi (WASAPI)
│   ├── SpectrumAnalyzer.cs     # WASAPI Loopback + 512-point FFT
│   ├── ScreenTimeService.cs    # Pelacak waktu layar harian
│   ├── NotificationService.cs  # Pendengar notifikasi Windows
│   ├── UpdateService.cs        # Cek update otomatis via GitHub Releases
│   ├── NativeMethods.cs        # Win32 P/Invoke
│   ├── Icons.cs                # Ikon vektor WPF
│   ├── Settings.cs             # Penyimpanan konfigurasi & startup registry
│   └── cat.ico                 # Ikon aplikasi kucing
├── installer/
│   └── InstallerWindow.cs      # Source wizard installer NekoBarSetup.exe
├── build.bat                   # Skrip kompilasi NekoBar.exe & NekoBarSetup.exe
├── run.bat / run_silent.vbs    # Skrip peluncur cepat
└── LICENSE
```

## Cara Build dari Source Code
Cukup jalankan **`build.bat`** di Windows 10/11 (menggunakan compiler `csc.exe` bawaan .NET Framework 4.x—tidak perlu menginstal Visual Studio atau .NET SDK):
```bat
build.bat
```
Output yang dihasilkan:
- `NekoBar.exe` — Aplikasi utama
- `NekoBarSetup.exe` — Installer mandiri siap distribusi (unggah file ini ke **GitHub Releases**)

## Dukungan
Suka dengan NekoBar? Anda dapat mendukung pengembangannya melalui [SociaBuzz](https://sociabuzz.com/icangbillabong/tribe).
