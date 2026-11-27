using System;

using System.Collections.Generic;

using System.Collections.ObjectModel;

using System.Diagnostics;

using System.IO;

using System.Linq;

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

    public class AudioEnhancementViewModel : ViewModelBase

    {

        private readonly IAudioEnhancementService _enhancementService;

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



        private AudioEnhancementSettings _settings = new();

        private bool _isProcessing;

        private bool _isAnalyzing;

        private string _statusText = Translator.GetString("EngineReady", "Ready");

        private int _progressValue;

        private CancellationTokenSource? _cts;

        private string _waveformImagePath = string.Empty;



        private string _outputFolderMode = "Default";

        private string _customOutputFolder = string.Empty;

        private string _outputFileName = string.Empty;



        public AudioEnhancementViewModel(
            IAudioEnhancementService enhancementService,
            IAudioPreviewService previewService,
            IStorageService storageService,
            IAudioProcessorService audioProcessor,
            ISettingsService? settingsService = null)
        {
            _enhancementService = enhancementService;
            _previewService = previewService;
            _storageService = storageService;
            _audioProcessor = audioProcessor;
            _settingsService = settingsService;



            BatchItems = new ObservableCollection<BatchEnhancementItem>();

            BrowseCommand = new RelayCommand(_ => BrowseFile());

            ClearSelectionCommand = new RelayCommand(_ => ClearSelection());

            EnhanceCommand = new RelayCommand(async _ => await EnhanceAudioAsync(), _ => CanProcess);

            CancelCommand = new RelayCommand(_ => CancelProcessing(), _ => IsProcessing || IsAnalyzing);

            ApplyMusicPresetCommand = new RelayCommand(_ => ApplyMusicPreset());

            ApplyVoicePresetCommand = new RelayCommand(_ => ApplyVoicePreset());
            OpenOutputFolderCommand = new RelayCommand(_ =>
            {
                string path = IsBatchMode ? GetBatchOutputDirectoryPath() : ResolveOutputDirectory(_selectedFilePath ?? string.Empty);
                ShellHelper.OpenFolder(path);
            });



            _customOutputFolder = _storageService.GetOutputsDirectory();

            _outputFileName = "Enhanced_Audio.mp3";
            _statusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsProcessing)
                {
                    StatusText = Translator.GetString("EngineReadyWork", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                }
                OnPropertyChanged(nameof(EnhancementActionText));
                OnPropertyChanged(nameof(BatchSelectionSummary));
            };
        }



        public ObservableCollection<BatchEnhancementItem> BatchItems { get; }



        public AudioEnhancementSettings Settings

        {

            get => _settings;

            set => SetProperty(ref _settings, value);

        }



        public bool HasSelectedFile => BatchItems.Count > 0;

        public bool IsBatchMode => BatchItems.Count > 1;

        public bool IsSingleFileMode => BatchItems.Count == 1;

        public bool IsSelectionEmpty => BatchItems.Count == 0;

        public bool ShowQueuePanel => IsSelectionEmpty || IsBatchMode;

        public int SelectedFilesCount => BatchItems.Count;

        public bool IsBusy => IsProcessing || IsAnalyzing;



        public string EnhancementActionText => IsBatchMode

            ? string.Format(Translator.GetString("EnhancementBatchActionText", "Enhance {0} files"), SelectedFilesCount)

            : Translator.GetString("EnhancementActionText", "Start Enhancing");



        public string BatchSelectionSummary => string.Format(

            Translator.GetString("EnhancementBatchSelectionSummary", "{0} files • sequential processing"),

            SelectedFilesCount);



        public bool IsProcessing

        {

            get => _isProcessing;

            set

            {

                SetProperty(ref _isProcessing, value);

                OnPropertyChanged(nameof(CanProcess));

                OnPropertyChanged(nameof(IsBusy));

            }

        }



        public bool IsAnalyzing

        {

            get => _isAnalyzing;

            set

            {

                SetProperty(ref _isAnalyzing, value);

                OnPropertyChanged(nameof(CanProcess));

                OnPropertyChanged(nameof(IsBusy));

            }

        }



        public bool CanProcess => HasSelectedFile && !IsProcessing && !IsAnalyzing;

        public string? SelectedFilePath => _selectedFilePath;



        public bool AutoGain

        {

            get => Settings.AutoGain;

            set { Settings.AutoGain = value; OnPropertyChanged(); }

        }



        public double ManualGainDb

        {

            get => Settings.ManualGainDb;

            set { Settings.ManualGainDb = value; OnPropertyChanged(); }

        }



        public bool NormalizeLoudness

        {

            get => Settings.NormalizeLoudness;

            set { Settings.NormalizeLoudness = value; OnPropertyChanged(); }

        }



        public bool ApplyLimiter

        {

            get => Settings.ApplyLimiter;

            set { Settings.ApplyLimiter = value; OnPropertyChanged(); }

        }



        public bool EnableNoiseReduction

        {

            get => Settings.EnableNoiseReduction;

            set { Settings.EnableNoiseReduction = value; OnPropertyChanged(); }

        }



        public int NoiseReductionPercent

        {

            get => Settings.NoiseReductionPercent;

            set { Settings.NoiseReductionPercent = value; OnPropertyChanged(); }

        }



        public bool EnableVocalClarity

        {

            get => Settings.EnableVocalClarity;

            set { Settings.EnableVocalClarity = value; OnPropertyChanged(); }

        }



        public int VocalClarityPercent

        {

            get => Settings.VocalClarityPercent;

            set { Settings.VocalClarityPercent = value; OnPropertyChanged(); }

        }



        public bool EnableHumRemoval

        {

            get => Settings.EnableHumRemoval;

            set { Settings.EnableHumRemoval = value; OnPropertyChanged(); }

        }



        public int HumRemovalFreq

        {

            get => Settings.HumRemovalFreq;

            set { Settings.HumRemovalFreq = value; OnPropertyChanged(); }

        }



        public bool EnableDeclick

        {

            get => Settings.EnableDeclick;

            set { Settings.EnableDeclick = value; OnPropertyChanged(); }

        }



        public int DeclickPercent

        {

            get => Settings.DeclickPercent;

            set { Settings.DeclickPercent = value; OnPropertyChanged(); }

        }



        public int HumRemovalChoiceIndex

        {

            get => Settings.HumRemovalFreq == 50 ? 0 : 1;

            set

            {

                Settings.HumRemovalFreq = value == 0 ? 50 : 60;

                OnPropertyChanged();

                OnPropertyChanged(nameof(HumRemovalFreq));

            }

        }



        public double ChannelBalance

        {

            get => Settings.ChannelBalance;

            set { Settings.ChannelBalance = value; OnPropertyChanged(); }

        }



        public string FileName { get => _fileName; set => SetProperty(ref _fileName, value); }

        public string FileFormat { get => _fileFormat; set => SetProperty(ref _fileFormat, value); }

        public string FileSize { get => _fileSize; set => SetProperty(ref _fileSize, value); }

        public string FileDuration { get => _fileDuration; set => SetProperty(ref _fileDuration, value); }

        public string FileBitrate { get => _fileBitrate; set => SetProperty(ref _fileBitrate, value); }

        public string SampleRateDisplay { get => _sampleRateDisplay; set => SetProperty(ref _sampleRateDisplay, value); }

        public string ChannelsDisplay { get => _channelsDisplay; set => SetProperty(ref _channelsDisplay, value); }



        public string OutputFileName

        {

            get => _outputFileName;

            set

            {

                if (!SetProperty(ref _outputFileName, value)) return;

                OnPropertyChanged(nameof(FinalOutputPathDisplay));

            }

        }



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



        public string FinalOutputPathDisplay
        {
            get
            {
                if (IsBatchMode && BatchItems.Count > 0)
                {
                    return GetBatchOutputDirectoryPath();
                }
                if (!string.IsNullOrWhiteSpace(_selectedFilePath))
                {
                    return GetOutputFilePath(_selectedFilePath, useSingleFileName: true);
                }
                return Path.Combine(_storageService.GetOutputsDirectory(), "Audio Enhancement");
            }
        }

        public string FinalOutputPathDisplayFormatted => PathHelper.FormatDisplayPath(FinalOutputPathDisplay);
        public ICommand OpenOutputFolderCommand { get; }



        public string WaveformImagePath { get => _waveformImagePath; set => SetProperty(ref _waveformImagePath, value); }

        public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

        public int ProgressValue { get => _progressValue; set => SetProperty(ref _progressValue, value); }



        public ICommand BrowseCommand { get; }

        public ICommand ClearSelectionCommand { get; }

        public ICommand EnhanceCommand { get; }

        public ICommand CancelCommand { get; }

        public ICommand ApplyMusicPresetCommand { get; }

        public ICommand ApplyVoicePresetCommand { get; }



        private void ApplyMusicPreset()

        {

            AutoGain = true;

            NormalizeLoudness = true;

            ApplyLimiter = true;

            EnableNoiseReduction = true;

            NoiseReductionPercent = 10;

            EnableVocalClarity = false;

            VocalClarityPercent = 5;

            EnableHumRemoval = false;

            HumRemovalFreq = 50;

            EnableDeclick = false;

            DeclickPercent = 0;

            ChannelBalance = 0.0;

            StatusText = Translator.GetString("MusicPresetApplied", "Music preset applied");

        }



        private void ApplyVoicePreset()

        {

            AutoGain = true;

            NormalizeLoudness = true;

            ApplyLimiter = true;

            EnableNoiseReduction = true;

            NoiseReductionPercent = 25;

            EnableVocalClarity = true;

            VocalClarityPercent = 40;

            EnableHumRemoval = false;

            HumRemovalFreq = 50;

            EnableDeclick = false;

            DeclickPercent = 0;

            ChannelBalance = 0.0;

            StatusText = Translator.GetString("VoicePresetApplied", "Speech preset applied");

        }



        private void BrowseFile()

        {

            var dlg = new Microsoft.Win32.OpenFileDialog

            {

                Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.opus;*.wma;*.mp4;*.mkv;*.mov|All Files|*.*",

                Multiselect = true

            };



            if (dlg.ShowDialog() == true)

                LoadFiles(dlg.FileNames);

        }



        public void LoadFile(string filePath) => LoadFiles(new[] { filePath });



        public void LoadFiles(IEnumerable<string> filePaths)

        {

            if (IsProcessing) return;



            var validFiles = filePaths

                .Where(File.Exists)

                .Distinct(StringComparer.OrdinalIgnoreCase)

                .ToArray();

            if (validFiles.Length == 0) return;



            BatchItems.Clear();

            foreach (var path in validFiles)

            {

                BatchItems.Add(new BatchEnhancementItem

                {

                    FilePath = path,

                    StatusText = Translator.GetString("BatchStatusWaiting", "Waiting"),

                    ProgressValue = 0

                });

            }



            _selectedFilePath = validFiles[0];

            LoadPrimaryFileDisplay(validFiles[0]);

            NotifySelectionChanged();

            _ = AnalyzeFileAsync(validFiles[0]);

        }



        private void LoadPrimaryFileDisplay(string filePath)

        {

            var info = new FileInfo(filePath);

            FileName = info.Name;

            FileSize = $"{info.Length / 1024.0 / 1024.0:F2} MB";

            FileFormat = info.Extension.TrimStart('.').ToUpperInvariant();

            FileDuration = string.Empty;

            FileBitrate = string.Empty;

            SampleRateDisplay = string.Empty;

            ChannelsDisplay = string.Empty;

            OutputFileName = Path.GetFileNameWithoutExtension(info.Name) + "_Enhanced.mp3";

        }



        private void NotifySelectionChanged()

        {

            OnPropertyChanged(nameof(HasSelectedFile));

            OnPropertyChanged(nameof(IsBatchMode));

            OnPropertyChanged(nameof(IsSingleFileMode));

            OnPropertyChanged(nameof(IsSelectionEmpty));

            OnPropertyChanged(nameof(ShowQueuePanel));

            OnPropertyChanged(nameof(SelectedFilesCount));

            OnPropertyChanged(nameof(SelectedFilePath));

            OnPropertyChanged(nameof(CanProcess));

            OnPropertyChanged(nameof(EnhancementActionText));

            OnPropertyChanged(nameof(BatchSelectionSummary));

            OnPropertyChanged(nameof(FinalOutputPathDisplay));

        }



        private void ClearSelection()

        {

            if (IsProcessing) return;

            BatchItems.Clear();

            _selectedFilePath = null;

            FileName = string.Empty;

            FileSize = string.Empty;

            FileFormat = string.Empty;

            FileDuration = string.Empty;

            FileBitrate = string.Empty;

            SampleRateDisplay = string.Empty;

            ChannelsDisplay = string.Empty;

            WaveformImagePath = string.Empty;

            ProgressValue = 0;

            StatusText = Translator.GetString("EngineReady", "Ready");

            NotifySelectionChanged();

        }



        private string ResolveOutputDirectory(string inputPath)

        {

            string outDir = _outputFolderMode switch

            {

                "Default" => _storageService.GetTaskOutputDirectory("Audio Enhancement", inputPath),

                "SourceDir" => Path.GetDirectoryName(inputPath) ?? _storageService.GetOutputsDirectory(),

                "SubDir" => Path.Combine(Path.GetDirectoryName(inputPath) ?? _storageService.GetOutputsDirectory(), "Enhanced"),

                _ => _customOutputFolder

            };



            Directory.CreateDirectory(outDir);

            return outDir;

        }



        private string GetBatchOutputDirectoryPath()

        {

            var sourceDirectories = BatchItems

                .Select(item => Path.GetDirectoryName(item.FilePath) ?? string.Empty)

                .Where(path => !string.IsNullOrWhiteSpace(path))

                .Distinct(StringComparer.OrdinalIgnoreCase)

                .ToArray();



            string defaultBatchDirectory = Path.Combine(
                _storageService.GetOutputsDirectory(),
                "Audio Enhancement",
                "Batch");



            return _outputFolderMode switch

            {

                "Default" => defaultBatchDirectory,

                "Custom" => string.IsNullOrWhiteSpace(_customOutputFolder) ? defaultBatchDirectory : _customOutputFolder,

                "SourceDir" when sourceDirectories.Length == 1 => sourceDirectories[0],

                "SubDir" when sourceDirectories.Length == 1 => Path.Combine(sourceDirectories[0], "Enhanced"),

                _ => defaultBatchDirectory

            };

        }



        private string ResolveBatchOutputDirectory()

        {

            string outDir = GetBatchOutputDirectoryPath();

            Directory.CreateDirectory(outDir);

            return outDir;

        }



        private string GetOutputFilePath(string inputPath, bool useSingleFileName, string? sharedBatchDirectory = null)

        {

            string outDir = !string.IsNullOrWhiteSpace(sharedBatchDirectory)

                ? sharedBatchDirectory

                : ResolveOutputDirectory(inputPath);

            string fileName = useSingleFileName

                ? OutputFileName

                : Path.GetFileNameWithoutExtension(inputPath) + "_Enhanced.mp3";

            return Path.Combine(outDir, fileName);

        }



        private static string MakeUniqueOutputPath(string outputPath)

        {

            if (!File.Exists(outputPath)) return outputPath;



            string folder = Path.GetDirectoryName(outputPath) ?? string.Empty;

            string baseName = Path.GetFileNameWithoutExtension(outputPath);

            string extension = Path.GetExtension(outputPath);

            int suffix = 2;

            string candidate;

            do

            {

                candidate = Path.Combine(folder, $"{baseName}_{suffix}{extension}");

                suffix++;

            } while (File.Exists(candidate));



            return candidate;

        }



        private bool TrySelectCustomOutputFolder()

        {

            var dialog = new Microsoft.Win32.OpenFolderDialog

            {

                Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString() ?? "Choose folder"

            };



            if (dialog.ShowDialog() != true)

                return false;



            _customOutputFolder = dialog.FolderName;

            return true;

        }



        private async Task AnalyzeFileAsync(string filePath)

        {

            IsAnalyzing = true;

            StatusText = Translator.GetString("AnalyzingAudioFile", "Analyzing file...");

            try

            {

                var streamInfo = await _audioProcessor.GetStreamInfoAsync(filePath);

                if (!string.Equals(filePath, _selectedFilePath, StringComparison.OrdinalIgnoreCase)) return;



                FileDuration = TimeSpan.FromSeconds(streamInfo.DurationSeconds).ToString(@"hh\:mm\:ss");

                FileBitrate = $"{streamInfo.Bitrate} kbps";

                SampleRateDisplay = FormatSampleRate(streamInfo.SampleRate);

                ChannelsDisplay = FormatChannels(streamInfo.Channels);



                var analysis = await _enhancementService.AnalyzeAudioAsync(filePath);

                if (AutoGain)

                    ManualGainDb = analysis.SuggestedGainDb;



                if (IsSingleFileMode)

                {

                    var tempImg = Path.Combine(Path.GetTempPath(), $"waveform_{Guid.NewGuid():N}.png");

                    await _audioProcessor.GenerateWaveformAsync(filePath, tempImg, 800, 150);

                    if (string.Equals(filePath, _selectedFilePath, StringComparison.OrdinalIgnoreCase))

                        WaveformImagePath = tempImg;

                }

                else

                {

                    WaveformImagePath = string.Empty;

                }

            }

            catch (Exception ex)

            {

                StatusText = Translator.GetString("AnalyzeFileFailed", "Analysis failed");

                Debug.WriteLine(ex);

            }

            finally

            {

                IsAnalyzing = false;

                if (!IsProcessing) StatusText = Translator.GetString("EngineReady", "Ready");

            }

        }



        private async Task EnhanceAudioAsync()

        {

            if (BatchItems.Count == 0) return;



            IsProcessing = true;

            ProgressValue = 0;

            _cts = new CancellationTokenSource();

            int completed = 0;

            int failed = 0;

            string? firstSuccessfulOutput = null;

            string? batchOutputDirectory = BatchItems.Count > 1 ? ResolveBatchOutputDirectory() : null;

            BatchEnhancementItem? currentItem = null;



            foreach (var item in BatchItems)

            {

                item.ProgressValue = 0;

                item.OutputPath = string.Empty;

                item.StatusText = Translator.GetString("BatchStatusWaiting", "Waiting");
                item.StatusKind = "Waiting";

            }



            try

            {

                int total = BatchItems.Count;

                foreach (var item in BatchItems)

                {

                    _cts.Token.ThrowIfCancellationRequested();

                    currentItem = item;

                    item.StatusText = Translator.GetString("BatchStatusProcessing", "Processing");
                    item.StatusKind = "Processing";

                    StatusText = string.Format(

                        Translator.GetString("EnhancementProcessingFileFormat", "Processing {0} of {1}"),

                        completed + failed + 1,

                        total);



                    try

                    {

                        var perFileSettings = CloneSettings(Settings);

                        if (perFileSettings.AutoGain)

                        {

                            var analysis = await _enhancementService.AnalyzeAudioAsync(item.FilePath, _cts.Token);

                            perFileSettings.ManualGainDb = analysis.SuggestedGainDb;

                        }



                        string requestedOutput = GetOutputFilePath(

                            item.FilePath,

                            useSingleFileName: total == 1,

                            sharedBatchDirectory: batchOutputDirectory);

                        string outputPath = MakeUniqueOutputPath(requestedOutput);

                        var fileProgress = new Progress<int>(value =>

                        {

                            item.ProgressValue = Math.Clamp(value, 0, 100);

                            int finishedFiles = completed + failed;

                            ProgressValue = Math.Clamp((finishedFiles * 100 + item.ProgressValue) / total, 0, 100);

                        });



                        await _enhancementService.EnhanceAudioAsync(

                            item.FilePath,

                            outputPath,

                            perFileSettings,

                            fileProgress,

                            _cts.Token);



                        item.OutputPath = outputPath;

                        item.ProgressValue = 100;

                        item.StatusText = Translator.GetString("BatchStatusCompleted", "Completed");
                        item.StatusKind = "Completed";

                        firstSuccessfulOutput ??= outputPath;

                        completed++;

                    }

                    catch (OperationCanceledException)

                    {

                        item.StatusText = Translator.GetString("BatchStatusCancelled", "Cancelled");
                        item.StatusKind = "Cancelled";

                        throw;

                    }

                    catch (Exception ex)

                    {

                        failed++;

                        item.ProgressValue = 0;

                        item.StatusText = Translator.GetString("BatchStatusFailed", "Failed");
                        item.StatusKind = "Failed";

                        item.OutputPath = ex.Message;

                        Debug.WriteLine(ex);



                        if (BatchItems.Count == 1)

                        {

                            MessageBox.Show(ex.Message, "Insight Audio Studio", MessageBoxButton.OK, MessageBoxImage.Error);

                        }

                    }

                }



                ProgressValue = 100;

                StatusText = failed == 0

                    ? string.Format(Translator.GetString("EnhancementBatchCompleteFormat", "Completed {0} files"), completed)

                    : string.Format(Translator.GetString("EnhancementBatchCompleteWithErrorsFormat", "Completed {0}; failed {1}"), completed, failed);



                if (BatchItems.Count > 1 && !string.IsNullOrWhiteSpace(batchOutputDirectory))

                {

                    OpenOutputDirectory(batchOutputDirectory);

                }

                else if (!string.IsNullOrWhiteSpace(firstSuccessfulOutput))

                {

                    OpenOutputLocation(firstSuccessfulOutput, selectFile: true);

                }

            }

            catch (OperationCanceledException)

            {

                if (currentItem != null && currentItem.ProgressValue < 100)

                    currentItem.StatusText = Translator.GetString("BatchStatusCancelled", "Cancelled");
                    currentItem.StatusKind = "Cancelled";

                StatusText = Translator.GetString("OperationCancelled", "Cancelled");

            }

            finally

            {

                IsProcessing = false;

                _cts?.Dispose();

                _cts = null;

            }

        }



        private static AudioEnhancementSettings CloneSettings(AudioEnhancementSettings source)

        {

            return new AudioEnhancementSettings

            {

                AutoGain = source.AutoGain,

                ManualGainDb = source.ManualGainDb,

                NormalizeLoudness = source.NormalizeLoudness,

                ApplyLimiter = source.ApplyLimiter,

                EnableNoiseReduction = source.EnableNoiseReduction,

                NoiseReductionPercent = source.NoiseReductionPercent,

                EnableVocalClarity = source.EnableVocalClarity,

                VocalClarityPercent = source.VocalClarityPercent,

                EnableHumRemoval = source.EnableHumRemoval,

                HumRemovalFreq = source.HumRemovalFreq,

                EnableDeclick = source.EnableDeclick,

                DeclickPercent = source.DeclickPercent,

                ChannelBalance = source.ChannelBalance

            };

        }



        private void OpenOutputDirectory(string folder)
        {
            if (_settingsService != null && !_settingsService.Settings.AutoOpenOutputFolder)
                return;

            try

            {

                if (Directory.Exists(folder))

                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });

            }

            catch

            {

                // Opening Explorer is a convenience only and must not mark processing as failed.

            }

        }



        private void OpenOutputLocation(string outputPath, bool selectFile)
        {
            if (_settingsService != null && !_settingsService.Settings.AutoOpenOutputFolder)
                return;

            try

            {

                if (selectFile)

                {

                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{outputPath}\"") { UseShellExecute = true });

                }

                else

                {

                    string folder = Path.GetDirectoryName(outputPath) ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(folder))

                        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });

                }

            }

            catch

            {

                // Opening Explorer is a convenience only and must not mark processing as failed.

            }

        }



        private void CancelProcessing() => _cts?.Cancel();



        private static string FormatSampleRate(int sampleRate)

        {

            if (sampleRate <= 0) return Translator.GetString("NotAvailable", "N/A");

            return sampleRate >= 1000 ? $"{sampleRate / 1000.0:F1} kHz" : $"{sampleRate} Hz";

        }



        private static string FormatChannels(int channels)

        {

            return channels <= 0 ? Translator.GetString("NotAvailable", "N/A") : channels.ToString();

        }

    }

}

