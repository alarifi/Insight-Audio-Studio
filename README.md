<div align="center">
  <img src="docs/assets/logo.png" alt="Insight Audio Studio Logo" width="132" height="132" />
  <h1>🎵 Insight Audio Studio</h1>
  <p><strong>The All-in-One AI Audio Workstation for Windows — Built for Creators, Podcasters, Studios & Engineers</strong></p>
  <p>
    <a href="../../releases"><img src="https://img.shields.io/badge/Download-Latest%20Installer%20(v1.0.0)-00F2FE?style=for-the-badge&logo=windows" alt="Download Installer" /></a>
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=for-the-badge&logo=dotnet" alt=".NET 8" />
    <img src="https://img.shields.io/badge/AI-Whisper%20%7C%20ONNX%20CUDA-10B981?style=for-the-badge" alt="AI Powered" />
    <img src="https://img.shields.io/badge/UI-Arabic%20%26%20English-F59E0B?style=for-the-badge" alt="Bilingual UI" />
  </p>
  <p>
    <em>Clean Architecture • GPU & CPU Accelerated • Offline-Ready AI Models • Instant Bilingual Switching</em>
  </p>
</div>

---

[Official Product Page (English)](https://software.insight-ye.com/software/insight-audio-studio) · [صفحة البرنامج الرسمية (بالعربية)](https://software.insight-ye.com/ar/software/insight-audio-studio)

## 🌟 About Insight Audio Studio

**Insight Audio Studio** is a fast, modern, standalone Windows desktop audio studio powered by state-of-the-art Artificial Intelligence and `FFmpeg` processing. Whether you are isolating vocals from music, transcribing hours of speech into accurate subtitles, repairing corrupted audio files, mastering loudness for streaming platforms, creating 3D/8D spatial audio, or batch-editing metadata and cover art — **everything is unified inside one sleek, dark-themed studio**.

> **Why choose Insight Audio Studio?**
> - **Zero Cloud Lock-in:** Runs locally on your Windows PC with automatic NVIDIA CUDA / CPU hardware detection.
> - **Lightweight Installer (< 150 MB):** Comes ready to use on first launch with built-in **Whisper Base**, plus one-click official in-app downloads for **Whisper Medium** and **Whisper Large** with live progress tracking.
> - **True Bilingual Experience:** Switch seamlessly between **Arabic (RTL)** and **English (LTR)** interfaces at any time.

---

## 🚀 Complete Suite of Services & Features

### 1. 🎙️ AI Voice & Music Separation
- Separate clean speech/vocals from background music and instruments with studio-grade precision powered by **ONNX Runtime** (`Kim_Vocal_2`).
- Export Vocals only, Music/Instrumental only, Subtitles only, or all outputs together in one click.

### 2. 📝 AI Speech-to-Text & Subtitle Generation (`whisper.cpp`)
- **Ready Out of the Box:** Includes **Whisper Base** (`ggml-base.bin`) pre-bundled in the installer for instant transcription.
- **On-Demand Pro Models:** Download **Whisper Medium** (`1.43 GB`) or **Whisper Large** (`1.54 GB`) directly inside the app from the official Hugging Face repository, complete with **live percentage, MB progress bar, and safe cancellation**.
- **16+ Languages:** Auto-detect or target Arabic, English, French, Spanish, German, Turkish, and more — including direct translation to English.
- **5 Export Formats:** `SRT`, `VTT`, `TXT`, `JSON`, and `LRC` lyrics.

### 3. 🛠️ Audio File Repair
- Diagnose and repair damaged, unplayable, or malformed audio containers and streams safely into clean standard outputs.

### 4. ✨ Audio Enhancement & Batch Mastering
- Broadcast-standard loudness normalization (**LUFS** / True Peak analysis), noise reduction, clarity boost, and customizable **EQ presets**.
- **Automatic Sequential Batch Mode:** Queue multiple audio files and process them cleanly with full cancellation support.

### 5. 🎧 Spatial Effects (3D / 8D Audio)
- Transform standard stereo tracks into immersive **3D / 8D spatial audio** with customizable pan movement (`L2R`, `R2L`, `Random`, `Fixed`), speed, and effect intensity.

### 6. ✂️ Multi-Segment Audio Trimmer
- Precision `HH:MM:SS.mmm` timecode trimming with **extract** or **remove** modes across multiple segments and an isolated live **segment preview player**.

### 7. 🔗 Audio Merger & 🔄 Format Converter
- Seamlessly merge multiple audio tracks in order or batch-convert audio/video files across `MP3`, `WAV`, `FLAC`, `AAC`, `OGG`, `M4A`, and more.

### 8. 🖼️ Cover Art & 🏷️ Metadata Editor
- Inspect technical stream info (`bitrate`, `sample rate`, `channels`, `duration`), edit ID3 tags (`Title`, `Artist`, `Album`, `Year`, `Genre`), embed/extract high-resolution cover art (`TagLibSharp`), and get optional smart metadata suggestions.

### 9. 🔐 Hardware-Bound Online Licensing
- Integrated activation and license verification from the **About & Licensing** panel connected to `software.insight-ye.com`.

---

## 📸 Screenshots

### English Interface
| Home Dashboard | AI Voice Separation & Transcription |
| :---: | :---: |
| ![Home](docs/screenshots/en/01_Home.png) | ![Dashboard](docs/screenshots/en/02_Dashboard.png) |

| Batch Audio Enhancement | Multi-Segment Audio Trimmer |
| :---: | :---: |
| ![Enhancement](docs/screenshots/en/06_AudioEnhancement_Batch.png) | ![Trimmer](docs/screenshots/en/07_AudioTrimmer.png) |

| Metadata & Cover Art Editor | About & Licensing |
| :---: | :---: |
| ![Metadata](docs/screenshots/en/10_MetadataManager_Loaded.png) | ![About](docs/screenshots/en/12_About.png) |

### Arabic Interface (الواجهة العربية)
| الواجهة الرئيسية | عزل الصوت والتفريغ الصوتي |
| :---: | :---: |
| ![Home AR](docs/screenshots/ar/01_Home.png) | ![Dashboard AR](docs/screenshots/ar/02_Dashboard.png) |

| إصلاح الملفات الصوتية | دمج الصوتيات |
| :---: | :---: |
| ![Repair AR](docs/screenshots/ar/03_AudioRepair.png) | ![Merger AR](docs/screenshots/ar/08_AudioMerger.png) |

---

## 📥 Download & Installation

1. Go to the [**Releases**](../../releases) section on GitHub.
2. Download **`InsightAudioStudio_Setup.exe`** (~147 MB).
3. Run the installer and launch **Insight Audio Studio** from your Start Menu or Desktop.

> **External Tools Note:** The installer includes the complete application and built-in **Whisper Base** model. `FFmpeg` / `FFprobe` and optional large AI models are automatically discovered from your local `tools/` folder, shared Insight `AI Models` directory, or system `PATH`.

---

## ⭐ Rate & Support This Project (5-Point Rating)

If **Insight Audio Studio** helped you in your audio production or workflow, please consider supporting us:
- **Rate us from 1 to 5 Stars (⭐⭐⭐⭐⭐)** by giving this repository a **Star ⭐** at the top right!
- **Share your 5-point review & suggestions** in [**GitHub Discussions / Issues**](../../issues):
  1. **Ease of Use (1–5 ⭐)**
  2. **AI Vocal Separation & Transcription Quality (1–5 ⭐)**
  3. **Audio Enhancement & Trimming Tools (1–5 ⭐)**
  4. **Performance & Speed (1–5 ⭐)**
  5. **Overall Experience (1–5 ⭐)**

Your feedback directly drives future updates and improvements!

---

## 🏗️ Developer Architecture & Build

- `src/AudioStudio.Core` — Domain models, enums, and service interfaces.
- `src/AudioStudio.Infrastructure` — FFmpeg/FFprobe, `whisper.cpp`, Vosk, ONNX vocal separation, online licensing, and `SharedResourceResolver`.
- `src/AudioStudio.Presentation` — WPF MVVM UI with `ar-SA` & `en-US` localization.
- `src/tests/test_ui_contracts.py` — Automated XAML & ViewModel contract verification suite (19/19 passing).

```powershell
# Build Release
dotnet build src/AudioStudio.sln -c Release

# Run UI Contract Tests
python src/tests/test_ui_contracts.py
```

---

## 🏷️ About Keywords & Tags

`insight-audio-studio` • `ai-audio-workstation` • `vocal-separator` • `onnx-runtime` • `whisper-cpp` • `speech-to-text` • `subtitle-generator` • `audio-enhancer` • `audio-repair` • `3d-8d-spatial-audio` • `audio-trimmer` • `audio-merger` • `audio-converter` • `metadata-editor` • `cover-art-editor` • `ffmpeg` • `dotnet-8` • `wpf-mvvm` • `windows-desktop` • `arabic-rtl`
