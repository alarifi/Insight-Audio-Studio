using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class AudioEffectsViewModel : ViewModelBase
    {
        private readonly IAudioEffectsService _effectsService;
        private readonly IAudioPreviewService _previewService;
        private readonly IStorageService _storageService;
        private readonly IAudioProcessorService _audioProcessor;
        private readonly ISettingsService? _settingsService;

        private string? _selectedFilePath;
        private string _fileName = string.Empty;
        private string _fileFormat = string.Empty;
        private string _fileSize = string.Empty;
        private string _fileDuration = string.Empty;
        private string _fileBitrate = string.Empty;
        private string _sampleRateDisplay = string.Empty;
        private string _channelsDisplay = string.Empty;

        private AudioEffectSettings _settings = new();
        private bool _isProcessing;
        private string _statusText = Translator.GetString("EngineReady", "Ready");
        private int _progressValue;
        private CancellationTokenSource? _cts;
        private string _waveformImagePath = string.Empty;
        private string _selectedPreset = "Custom";
        private bool _isApplyingPreset;
        private int _wetMixPercent = 70;

        private string _outputFolderMode = "Default";
        private string _customOutputFolder = string.Empty;
        private string _outputFileName = string.Empty;

        public AudioEffectsViewModel(
            IAudioEffectsService effectsService,
            IAudioPreviewService previewService,
            IStorageService storageService,
            IAudioProcessorService audioProcessor,
            ISettingsService? settingsService = null)
        {
            _effectsService = effectsService;
            _previewService = previewService;
            _storageService = storageService;
            _audioProcessor = audioProcessor;
            _settingsService = settingsService;

            BrowseCommand = new RelayCommand(_ => BrowseFile());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelection());
            ApplyEffectsCommand = new RelayCommand(async _ => await ApplyEffectsAsync(), _ => CanProcess);
            OpenOutputFolderCommand = new RelayCommand(_ => ShellHelper.OpenFolder(string.IsNullOrEmpty(_selectedFilePath) ? _storageService.GetTaskOutputDirectory("Audio Effects") : GetOutputFilePath()));
            CancelCommand = new RelayCommand(_ => CancelProcessing(), _ => IsProcessing);

            _customOutputFolder = _storageService.GetOutputsDirectory();
            _outputFileName = "Effected_Audio.mp3";
            _statusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";
            Settings.OriginalLevelPercent = 30;
            Settings.EffectLevelPercent = 70;

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsProcessing)
                {
                    StatusText = Translator.GetString("EngineReadyWork", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                }
            };
        }

        public AudioEffectSettings Settings
        {
            get => _settings;
            set => SetProperty(ref _settings, value);
        }

        public bool HasSelectedFile => !string.IsNullOrEmpty(_selectedFilePath);

        public string? SelectedFilePath => _selectedFilePath;

        public bool IsProcessing
        {
            get => _isProcessing;
            set { SetProperty(ref _isProcessing, value); OnPropertyChanged(nameof(CanProcess)); }
        }

        public bool CanProcess => HasSelectedFile && !IsProcessing;

        public int EffectStrengthPercent
        {
            get => Settings.EffectStrengthPercent;
            set
            {
                Settings.EffectStrengthPercent = value;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public int MovementSpeedPercent
        {
            get => Settings.MovementSpeedPercent;
            set
            {
                Settings.MovementSpeedPercent = value;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public int StereoWidthPercent
        {
            get => Settings.StereoWidthPercent;
            set
            {
                Settings.StereoWidthPercent = value;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public int EchoDepthPercent
        {
            get => Settings.EchoDepthPercent;
            set
            {
                Settings.EchoDepthPercent = value;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public int RoomSizePercent
        {
            get => Settings.RoomSizePercent;
            set
            {
                Settings.RoomSizePercent = value;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public int OriginalLevelPercent
        {
            get => Settings.OriginalLevelPercent;
            set
            {
                Settings.OriginalLevelPercent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DryMixPercent));
                MarkPresetCustom();
            }
        }

        public int EffectLevelPercent
        {
            get => Settings.EffectLevelPercent;
            set
            {
                Settings.EffectLevelPercent = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WetMixPercent));
                MarkPresetCustom();
            }
        }

        public int WetMixPercent
        {
            get => _wetMixPercent;
            set
            {
                var clamped = Math.Clamp(value, 0, 100);
                if (!SetProperty(ref _wetMixPercent, clamped)) return;
                Settings.EffectLevelPercent = _wetMixPercent;
                Settings.OriginalLevelPercent = 100 - _wetMixPercent;
                OnPropertyChanged(nameof(DryMixPercent));
                MarkPresetCustom();
            }
        }

        public int DryMixPercent => 100 - WetMixPercent;

        public string MovementDirection
        {
            get => Settings.MovementDirection;
            set
            {
                if (string.Equals(Settings.MovementDirection, value, StringComparison.OrdinalIgnoreCase)) return;
                Settings.MovementDirection = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsManualDirection));
                MarkPresetCustom();
            }
        }

        public bool IsManualDirection => string.Equals(Settings.MovementDirection, "Fixed", StringComparison.OrdinalIgnoreCase);

        public int ManualPanPercent
        {
            get => Settings.ManualPanPercent;
            set
            {
                int clamped = Math.Clamp(value, -100, 100);
                if (Settings.ManualPanPercent == clamped) return;
                Settings.ManualPanPercent = clamped;
                OnPropertyChanged();
                MarkPresetCustom();
            }
        }

        public string PresetName
        {
            get => Settings.PresetName;
            set
            {
                Settings.PresetName = value;
                OnPropertyChanged();
            }
        }

        public string SelectedPreset
        {
            get => _selectedPreset;
            set
            {
                if (!SetProperty(ref _selectedPreset, value)) return;
                if (_isApplyingPreset) return;

                if (string.Equals(value, "Custom", StringComparison.OrdinalIgnoreCase))
                {
                    PresetName = "Custom";
                    return;
                }

                ApplyPreset(value);
            }
        }

        public string FileName { get => _fileName; set => SetProperty(ref _fileName, value); }
        public string FileFormat { get => _fileFormat; set => SetProperty(ref _fileFormat, value); }
        public string FileSize { get => _fileSize; set => SetProperty(ref _fileSize, value); }
        public string FileDuration { get => _fileDuration; set => SetProperty(ref _fileDuration, value); }
        public string FileBitrate { get => _fileBitrate; set => SetProperty(ref _fileBitrate, value); }
        public string SampleRateDisplay { get => _sampleRateDisplay; set => SetProperty(ref _sampleRateDisplay, value); }
        public string ChannelsDisplay { get => _channelsDisplay; set => SetProperty(ref _channelsDisplay, value); }

        public string OutputFileName { get => _outputFileName; set => SetProperty(ref _outputFileName, value); }

        public int OutputFolderModeIndex
        {
            get => _outputFolderMode == "Default" ? 0 :
                   _outputFolderMode == "SourceDir" ? 1 :
                   _outputFolderMode == "SubDir" ? 2 : 3;
            set
            {
                int requestedMode = value;
                if (requestedMode == 3 && !TrySelectCustomOutputFolder())
                    requestedMode = 0;

                _outputFolderMode = requestedMode switch
                {
                    0 => "Default",
                    1 => "SourceDir",
                    2 => "SubDir",
                    _ => "Custom"
                };
                OnPropertyChanged();
                OnPropertyChanged(nameof(FinalOutputPathDisplay));
            }
        }

        public string FinalOutputPathDisplay => string.IsNullOrEmpty(_selectedFilePath) ? GetOutputDirectory() : GetOutputFilePath();
        public string FinalOutputPathDisplayFormatted => PathHelper.FormatDisplayPath(FinalOutputPathDisplay);
        public ICommand OpenOutputFolderCommand { get; }
        public string WaveformImagePath { get => _waveformImagePath; set => SetProperty(ref _waveformImagePath, value); }

        public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }
        public int ProgressValue { get => _progressValue; set => SetProperty(ref _progressValue, value); }

        public ICommand BrowseCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand ApplyEffectsCommand { get; }
        public ICommand CancelCommand { get; }

        private void BrowseFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.opus;*.wma;*.mp4;*.mkv;*.mov|All Files|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                LoadFile(dlg.FileName);
            }
        }

        public void LoadFile(string filePath)
        {
            _selectedFilePath = filePath;
            var info = new FileInfo(filePath);
            FileName = info.Name;
            FileSize = $"{info.Length / 1024.0 / 1024.0:F2} MB";
            FileFormat = info.Extension.TrimStart('.').ToUpperInvariant();
            FileDuration = string.Empty;
            FileBitrate = string.Empty;
            SampleRateDisplay = string.Empty;
            ChannelsDisplay = string.Empty;
            OutputFileName = Path.GetFileNameWithoutExtension(info.Name) + "_3D_Audio.mp3";

            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFilePath));
            OnPropertyChanged(nameof(CanProcess));
            OnPropertyChanged(nameof(FinalOutputPathDisplay));
            OnPropertyChanged(nameof(WetMixPercent));
            OnPropertyChanged(nameof(DryMixPercent));

            _ = GetStreamInfoAsync(filePath);
        }

        private void ClearSelection()
        {
            _selectedFilePath = null;
            FileName = string.Empty;
            FileFormat = string.Empty;
            FileSize = string.Empty;
            FileDuration = string.Empty;
            FileBitrate = string.Empty;
            SampleRateDisplay = string.Empty;
            ChannelsDisplay = string.Empty;
            WaveformImagePath = string.Empty;
            StatusText = Translator.GetString("EngineReady", "Ready");
            SelectedPreset = "Custom";

            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFilePath));
            OnPropertyChanged(nameof(CanProcess));
        }

        private string GetOutputDirectory()
        {
            string outDir;
            if (_outputFolderMode == "Default")
            {
                outDir = _storageService.GetTaskOutputDirectory("Audio Effects", _selectedFilePath);
            }
            else if (_outputFolderMode == "SourceDir")
            {
                outDir = !string.IsNullOrEmpty(_selectedFilePath) ? (Path.GetDirectoryName(_selectedFilePath) ?? "") : _storageService.GetTaskOutputDirectory("Audio Effects");
            }
            else if (_outputFolderMode == "SubDir")
            {
                outDir = !string.IsNullOrEmpty(_selectedFilePath) ? Path.Combine(Path.GetDirectoryName(_selectedFilePath) ?? "", "Effects") : Path.Combine(_storageService.GetTaskOutputDirectory("Audio Effects"), "Effects");
            }
            else
            {
                outDir = !string.IsNullOrEmpty(_customOutputFolder) ? _customOutputFolder : _storageService.GetTaskOutputDirectory("Audio Effects");
            }

            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                try { Directory.CreateDirectory(outDir); } catch { }
            }

            return outDir;
        }

        private string GetOutputFilePath()
        {
            if (string.IsNullOrEmpty(_selectedFilePath)) return string.Empty;

            string outDir;
            if (_outputFolderMode == "Default")
            {
                outDir = _storageService.GetTaskOutputDirectory("Audio Effects", _selectedFilePath);
            }
            else if (_outputFolderMode == "SourceDir")
            {
                outDir = Path.GetDirectoryName(_selectedFilePath) ?? "";
            }
            else if (_outputFolderMode == "SubDir")
            {
                outDir = Path.Combine(Path.GetDirectoryName(_selectedFilePath) ?? "", "Effects");
            }
            else
            {
                outDir = _customOutputFolder;
            }

            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                try { Directory.CreateDirectory(outDir); } catch { }
            }

            return Path.Combine(outDir, OutputFileName);
        }

        private bool TrySelectCustomOutputFolder()
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString()
                    ?? "Choose folder"
            };

            if (dialog.ShowDialog() != true)
                return false;

            _customOutputFolder = dialog.FolderName;
            return true;
        }

        private async Task GetStreamInfoAsync(string filePath)
        {
            StatusText = Translator.GetString("ReadingAudioFile", "جارٍ قراءة الملف...");
            try
            {
                var streamInfo = await _audioProcessor.GetStreamInfoAsync(filePath);
                FileDuration = TimeSpan.FromSeconds(streamInfo.DurationSeconds).ToString(@"hh\:mm\:ss");
                FileBitrate = $"{streamInfo.Bitrate} kbps";
                SampleRateDisplay = FormatSampleRate(streamInfo.SampleRate);
                ChannelsDisplay = FormatChannels(streamInfo.Channels);

                var tempImg = Path.Combine(Path.GetTempPath(), $"waveform_{Guid.NewGuid():N}.png");
                await _audioProcessor.GenerateWaveformAsync(filePath, tempImg, 800, 150);
                WaveformImagePath = tempImg;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            finally
            {
                if (!IsProcessing) StatusText = Translator.GetString("EngineReady", "Ready");
            }
        }

        private async Task ApplyEffectsAsync()
        {
            if (string.IsNullOrEmpty(_selectedFilePath)) return;

            IsProcessing = true;
            ProgressValue = 10;
            StatusText = Translator.GetString("ApplyingEffects", "جارٍ تطبيق المؤثرات...");
            _cts = new CancellationTokenSource();

            try
            {
                string outputPath = GetOutputFilePath();
                if (File.Exists(outputPath))
                {
                    outputPath = Path.Combine(
                        Path.GetDirectoryName(outputPath) ?? "",
                        Path.GetFileNameWithoutExtension(outputPath) + "_" + DateTime.Now.Ticks + Path.GetExtension(outputPath));
                }

                await _effectsService.ApplyEffectsAsync(_selectedFilePath, outputPath, Settings, _cts.Token);

                ProgressValue = 100;
                StatusText = Translator.GetString("OperationComplete", "اكتمل بنجاح!");

                if (_settingsService?.Settings.AutoOpenOutputFolder ?? true)
                {
                    ShellHelper.OpenFolder(outputPath);
                }
            }
            catch (OperationCanceledException)
            {
                StatusText = Translator.GetString("OperationCancelled", "تم الإلغاء");
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("OperationFailed", "فشل في المعالجة");
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsProcessing = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        private void CancelProcessing()
        {
            _cts?.Cancel();
        }

        private void MarkPresetCustom()
        {
            if (_isApplyingPreset) return;

            if (!string.Equals(SelectedPreset, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                SelectedPreset = "Custom";
            }
            else
            {
                PresetName = "Custom";
            }
        }

        private void ApplyPreset(string presetName)
        {
            _isApplyingPreset = true;
            try
            {
                PresetName = presetName;
                Settings.ManualPanPercent = 0;
                OnPropertyChanged(nameof(ManualPanPercent));

                switch (presetName)
                {
                    case "Stereo Wide":
                        EffectStrengthPercent = 55;
                        MovementSpeedPercent = 30;
                        StereoWidthPercent = 145;
                        EchoDepthPercent = 10;
                        RoomSizePercent = 20;
                        WetMixPercent = 55;
                        MovementDirection = "Fixed";
                        break;
                    case "3D Audio":
                        EffectStrengthPercent = 78;
                        MovementSpeedPercent = 55;
                        StereoWidthPercent = 155;
                        EchoDepthPercent = 24;
                        RoomSizePercent = 36;
                        WetMixPercent = 68;
                        MovementDirection = "Circular";
                        break;
                    case "6D Audio":
                        EffectStrengthPercent = 84;
                        MovementSpeedPercent = 66;
                        StereoWidthPercent = 170;
                        EchoDepthPercent = 30;
                        RoomSizePercent = 42;
                        WetMixPercent = 72;
                        MovementDirection = "Circular";
                        break;
                    case "8D Audio":
                        EffectStrengthPercent = 90;
                        MovementSpeedPercent = 75;
                        StereoWidthPercent = 180;
                        EchoDepthPercent = 36;
                        RoomSizePercent = 52;
                        WetMixPercent = 76;
                        MovementDirection = "Circular";
                        break;
                    case "16D Experience":
                        EffectStrengthPercent = 95;
                        MovementSpeedPercent = 88;
                        StereoWidthPercent = 190;
                        EchoDepthPercent = 42;
                        RoomSizePercent = 60;
                        WetMixPercent = 82;
                        MovementDirection = "Random";
                        break;
                    case "Circular Motion":
                        EffectStrengthPercent = 78;
                        MovementSpeedPercent = 58;
                        StereoWidthPercent = 150;
                        EchoDepthPercent = 18;
                        RoomSizePercent = 32;
                        WetMixPercent = 66;
                        MovementDirection = "Circular";
                        break;
                    case "Concert Hall":
                        EffectStrengthPercent = 70;
                        MovementSpeedPercent = 20;
                        StereoWidthPercent = 125;
                        EchoDepthPercent = 52;
                        RoomSizePercent = 88;
                        WetMixPercent = 60;
                        MovementDirection = "Fixed";
                        break;
                    case "Studio Room":
                        EffectStrengthPercent = 52;
                        MovementSpeedPercent = 18;
                        StereoWidthPercent = 110;
                        EchoDepthPercent = 16;
                        RoomSizePercent = 32;
                        WetMixPercent = 45;
                        MovementDirection = "Fixed";
                        break;
                    case "Vocal Space":
                        EffectStrengthPercent = 60;
                        MovementSpeedPercent = 22;
                        StereoWidthPercent = 118;
                        EchoDepthPercent = 12;
                        RoomSizePercent = 26;
                        WetMixPercent = 40;
                        MovementDirection = "Fixed";
                        break;
                    case "Bass Boost":
                        EffectStrengthPercent = 90;
                        MovementSpeedPercent = 15;
                        StereoWidthPercent = 120;
                        EchoDepthPercent = 10;
                        RoomSizePercent = 20;
                        WetMixPercent = 62;
                        MovementDirection = "Fixed";
                        break;
                    case "Echo":
                        EffectStrengthPercent = 68;
                        MovementSpeedPercent = 40;
                        StereoWidthPercent = 130;
                        EchoDepthPercent = 70;
                        RoomSizePercent = 74;
                        WetMixPercent = 64;
                        MovementDirection = "Fixed";
                        break;
                    case "Reverb":
                        EffectStrengthPercent = 72;
                        MovementSpeedPercent = 42;
                        StereoWidthPercent = 138;
                        EchoDepthPercent = 58;
                        RoomSizePercent = 80;
                        WetMixPercent = 66;
                        MovementDirection = "Fixed";
                        break;
                    default:
                        PresetName = "Custom";
                        break;
                }
            }
            finally
            {
                _isApplyingPreset = false;
                OnPropertyChanged(nameof(DryMixPercent));
                OnPropertyChanged(nameof(WetMixPercent));
            }
        }

        private static string FormatSampleRate(int sampleRate)
        {
            if (sampleRate <= 0) return Translator.GetString("NotAvailable", "غير متوفر");
            return sampleRate >= 1000 ? $"{sampleRate / 1000.0:F1} kHz" : $"{sampleRate} Hz";
        }

        private static string FormatChannels(int channels)
        {
            return channels <= 0 ? Translator.GetString("NotAvailable", "غير متوفر") : channels.ToString();
        }
    }
}
