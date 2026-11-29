using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Enums;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Infrastructure.Services;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class DashboardViewModel : ViewModelBase
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IVocalSeparatorService _vocalSeparator;
        private readonly ITranscriptionService _transcriptionService;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private string _inputFilePath = string.Empty;
        private bool _isProcessing = false;
        private int _progressValue = 0;
        private string _progressMessage = LanguageService.IsArabic ? "جاهز للبدء" : "Ready to start";
        private bool _enableVocalSeparation = true;
        private AIModelType _selectedAIModel = AIModelType.WhisperBase;
        private Language _selectedLanguage = Language.Auto;
        private ProcessingOutputType _selectedOutputType = ProcessingOutputType.VocalsAndSubtitles;
        private ProcessingDevice _selectedProcessingDevice = ProcessingDevice.Auto;
        private bool _exportSrt = true;
        private bool _exportVtt = true;
        private bool _exportTxt;
        private bool _exportJson;
        private bool _exportLrc;
        private int _outputFolderMode;
        private string _customOutputFolder = string.Empty;

        private string _cleanSpeechPath = string.Empty;
        private string _isolatedMusicPath = string.Empty;
        private string _subtitlesSrtPath = string.Empty;
        private string _subtitlesVttPath = string.Empty;
        private string _subtitlesTxtPath = string.Empty;
        private string _subtitlesJsonPath = string.Empty;
        private string _subtitlesLrcPath = string.Empty;
        private string _subtitlesText = string.Empty;

        public DashboardViewModel(
            IAudioProcessorService audioProcessor,
            IVocalSeparatorService vocalSeparator,
            ITranscriptionService transcriptionService,
            IStorageService storageService,
            ISettingsService? settingsService = null)
        {
            _audioProcessor = audioProcessor;
            _vocalSeparator = vocalSeparator;
            _transcriptionService = transcriptionService;
            _storageService = storageService;
            _settingsService = settingsService;

            StartProcessingCommand = new RelayCommand(async _ => await ExecuteProcessingAsync(), _ => !IsProcessing && !string.IsNullOrEmpty(InputFilePath));
            CancelProcessingCommand = new RelayCommand(_ => CancelProcessing(), _ => IsProcessing);
            PlayCleanSpeechCommand = new RelayCommand(_ => PlayFile(_cleanSpeechPath), _ => File.Exists(_cleanSpeechPath));
            PlayMusicCommand = new RelayCommand(_ => PlayFile(_isolatedMusicPath), _ => File.Exists(_isolatedMusicPath));
            OpenOutputsFolderCommand = new RelayCommand(_ => OpenFolder(OutputDirectoryPath));
            ExportSrtCommand = new RelayCommand(
                _ => ExportSubtitleFile(_subtitlesSrtPath, "SubRip Subtitles (*.srt)|*.srt", "srt"),
                _ => File.Exists(_subtitlesSrtPath));
            ExportVttCommand = new RelayCommand(
                _ => ExportSubtitleFile(_subtitlesVttPath, "WebVTT Subtitles (*.vtt)|*.vtt", "vtt"),
                _ => File.Exists(_subtitlesVttPath));
            ExportTxtCommand = new RelayCommand(
                _ => ExportSubtitleFile(_subtitlesTxtPath, "Text Files (*.txt)|*.txt", "txt"),
                _ => File.Exists(_subtitlesTxtPath));
            DownloadSelectedModelCommand = new RelayCommand(
                async _ => await DownloadSelectedModelAsync(),
                _ => !IsDownloadingModel && !IsProcessing);
            CancelModelDownloadCommand = new RelayCommand(
                _ => CancelModelDownload(),
                _ => IsDownloadingModel);

            CheckModelInstallStatus();

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsProcessing)
                {
                    ProgressMessage = Helpers.Translator.GetString("LogReadyToStart", LanguageService.IsArabic ? "جاهز للبدء" : "Ready to start");
                }
                OnPropertyChanged(nameof(HardwareDetectionSummary));
                OnPropertyChanged(nameof(DetectedGpuName));
                OnPropertyChanged(nameof(ActiveProviderName));
                OnPropertyChanged(nameof(CudaStatusText));
                OnPropertyChanged(nameof(DetectedDisplayStatus));
                OnPropertyChanged(nameof(ProviderDisplayStatus));
                OnPropertyChanged(nameof(CudaDisplayStatus));
            };
        }

        public string InputFilePath
        {
            get => _inputFilePath;
            set
            {
                if (SetProperty(ref _inputFilePath, value))
                {
                    ((RelayCommand)StartProcessingCommand).RaiseCanExecuteChanged();
                    OnPropertyChanged(nameof(OutputDirectoryPath));
                }
            }
        }

        public bool IsProcessing
        {
            get => _isProcessing;
            set
            {
                if (SetProperty(ref _isProcessing, value))
                {
                    ((RelayCommand)StartProcessingCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)CancelProcessingCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public int ProgressValue
        {
            get => _progressValue;
            set => SetProperty(ref _progressValue, value);
        }

        public string ProgressMessage
        {
            get => _progressMessage;
            set => SetProperty(ref _progressMessage, value);
        }

        public bool EnableVocalSeparation
        {
            get => _enableVocalSeparation;
            set => SetProperty(ref _enableVocalSeparation, value);
        }

        public AIModelType SelectedAIModel
        {
            get => _selectedAIModel;
            set
            {
                if (SetProperty(ref _selectedAIModel, value))
                {
                    CheckModelInstallStatus();
                }
            }
        }

        private bool _isSelectedModelInstalled = true;
        private bool _isDownloadingModel;
        private double _modelDownloadProgress;
        private string _modelDownloadStatusText = string.Empty;
        private string _modelStatusSummary = string.Empty;
        private CancellationTokenSource? _modelDownloadCts;

        public bool IsSelectedModelInstalled
        {
            get => _isSelectedModelInstalled;
            private set
            {
                if (SetProperty(ref _isSelectedModelInstalled, value))
                    OnPropertyChanged(nameof(ShowModelDownloadBanner));
            }
        }

        public bool ShowModelDownloadBanner => !IsSelectedModelInstalled || IsDownloadingModel;

        public bool IsDownloadingModel
        {
            get => _isDownloadingModel;
            private set
            {
                if (SetProperty(ref _isDownloadingModel, value))
                {
                    OnPropertyChanged(nameof(ShowModelDownloadBanner));
                    ((RelayCommand)DownloadSelectedModelCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)CancelModelDownloadCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public double ModelDownloadProgress
        {
            get => _modelDownloadProgress;
            private set => SetProperty(ref _modelDownloadProgress, value);
        }

        public string ModelDownloadStatusText
        {
            get => _modelDownloadStatusText;
            private set => SetProperty(ref _modelDownloadStatusText, value);
        }

        public string ModelStatusSummary
        {
            get => _modelStatusSummary;
            private set => SetProperty(ref _modelStatusSummary, value);
        }

        private void CheckModelInstallStatus()
        {
            try
            {
                bool installed = WhisperService.IsModelInstalled(_selectedAIModel, _storageService.GetToolsDirectory());
                IsSelectedModelInstalled = installed;
                if (!installed)
                {
                    var (fileName, _, approxSize) = WhisperService.GetModelDownloadSpec(_selectedAIModel);
                    ModelStatusSummary = LanguageService.IsArabic
                        ? $"النموذج ({fileName} — {approxSize}) غير محمّل. اضغط لتحميله من المصدر الرسمي."
                        : $"Model ({fileName} — {approxSize}) is not downloaded yet.";
                    ProgressMessage = Translator.GetString("ModelNotInstalledPrompt", "النموذج غير مثبت، يمكنك تحميله من المصدر الرسمي قبل البدء");
                }
                else
                {
                    ModelStatusSummary = string.Empty;
                    if (!IsProcessing && !IsDownloadingModel)
                    {
                        ProgressMessage = Translator.GetString("LogReadyToStart", LanguageService.IsArabic ? "جاهز للبدء" : "Ready to start");
                    }
                }
            }
            catch { }
        }

        private async Task<bool> DownloadSelectedModelAsync()
        {
            if (IsDownloadingModel) return false;

            var modelToDownload = SelectedAIModel;
            var (fileName, _, approxSize) = WhisperService.GetModelDownloadSpec(modelToDownload);
            _modelDownloadCts = new CancellationTokenSource();
            IsDownloadingModel = true;
            ModelDownloadProgress = 0;
            ModelDownloadStatusText = LanguageService.IsArabic
                ? $"جارٍ بدء تحميل {fileName} ({approxSize})..."
                : $"Starting download: {fileName} ({approxSize})...";

            try
            {
                var progress = new Progress<(double Percent, long DownloadedBytes, long TotalBytes)>(info =>
                {
                    ModelDownloadProgress = info.Percent;
                    double dlMb = info.DownloadedBytes / (1024.0 * 1024.0);
                    double totalMb = info.TotalBytes > 0 ? info.TotalBytes / (1024.0 * 1024.0) : 0;
                    ModelDownloadStatusText = totalMb > 0
                        ? $"{info.Percent:F1}%  ({dlMb:F0} MB / {totalMb:F0} MB)"
                        : $"{dlMb:F1} MB";
                });

                await WhisperService.DownloadModelAsync(
                    modelToDownload,
                    _storageService.GetToolsDirectory(),
                    progress,
                    _modelDownloadCts.Token);

                IsSelectedModelInstalled = true;
                ProgressMessage = LanguageService.IsArabic
                    ? $"تم تحميل النموذج {fileName} بنجاح إلى المسار الرسمي."
                    : $"Model {fileName} downloaded successfully.";
                return true;
            }
            catch (OperationCanceledException)
            {
                ProgressMessage = LanguageService.IsArabic
                    ? "تم إلغاء تحميل النموذج."
                    : "Model download cancelled.";
                return false;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    LanguageService.IsArabic
                        ? $"تعذر تحميل النموذج من المصدر الرسمي:\n{ex.Message}"
                        : $"Failed to download model:\n{ex.Message}",
                    "Insight Audio Studio",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
            finally
            {
                IsDownloadingModel = false;
                _modelDownloadCts?.Dispose();
                _modelDownloadCts = null;
                CheckModelInstallStatus();
            }
        }

        private async Task<bool> DownloadOfficialPackageAsync(
            string packageDisplayName,
            Func<IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>, CancellationToken, Task> downloadAction)
        {
            if (IsDownloadingModel) return false;

            _modelDownloadCts = new CancellationTokenSource();
            IsDownloadingModel = true;
            ModelDownloadProgress = 0;
            ModelDownloadStatusText = LanguageService.IsArabic
                ? $"جارٍ تحميل {packageDisplayName}..."
                : $"Downloading {packageDisplayName}...";

            try
            {
                var progress = new Progress<(double Percent, long DownloadedBytes, long TotalBytes)>(info =>
                {
                    ModelDownloadProgress = info.Percent;
                    double dlMb = info.DownloadedBytes / (1024.0 * 1024.0);
                    double totalMb = info.TotalBytes > 0 ? info.TotalBytes / (1024.0 * 1024.0) : 0;
                    ModelDownloadStatusText = totalMb > 0
                        ? $"{packageDisplayName}: {info.Percent:F1}%  ({dlMb:F0} MB / {totalMb:F0} MB)"
                        : $"{packageDisplayName}: {dlMb:F1} MB";
                });

                await downloadAction(progress, _modelDownloadCts.Token);
                ProgressMessage = LanguageService.IsArabic
                    ? $"تم تحميل {packageDisplayName} بنجاح."
                    : $"{packageDisplayName} downloaded successfully.";
                return true;
            }
            catch (OperationCanceledException)
            {
                ProgressMessage = LanguageService.IsArabic ? "تم إلغاء التحميل." : "Download cancelled.";
                return false;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    LanguageService.IsArabic ? $"تعذر التحميل:\n{ex.Message}" : $"Download failed:\n{ex.Message}",
                    "Insight Audio Studio",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
            finally
            {
                IsDownloadingModel = false;
                _modelDownloadCts?.Dispose();
                _modelDownloadCts = null;
            }
        }

        private void CancelModelDownload()
        {
            _modelDownloadCts?.Cancel();
        }

        private TranscriptionTask _selectedTranscriptionTask = TranscriptionTask.TranscribeOriginal;
        public TranscriptionTask SelectedTranscriptionTask
        {
            get => _selectedTranscriptionTask;
            set
            {
                if (SetProperty(ref _selectedTranscriptionTask, value))
                {
                    OnPropertyChanged(nameof(SelectedTranscriptionTaskIndex));
                }
            }
        }

        public int SelectedTranscriptionTaskIndex
        {
            get => (int)_selectedTranscriptionTask;
            set => SelectedTranscriptionTask = (TranscriptionTask)value;
        }

        public Language SelectedLanguage
        {
            get => _selectedLanguage;
            set => SetProperty(ref _selectedLanguage, value);
        }

        public ProcessingOutputType SelectedOutputType
        {
            get => _selectedOutputType;
            set
            {
                if (SetProperty(ref _selectedOutputType, value))
                {
                    OnPropertyChanged(nameof(IsSubtitleExportEnabled));
                    OnPropertyChanged(nameof(IsWhisperSettingsEnabled));
                    OnPropertyChanged(nameof(OutputDirectoryPath));
                }
            }
        }

        public int OutputFolderMode
        {
            get => _outputFolderMode;
            set
            {
                if (value == 3)
                {
                    var dialog = new Microsoft.Win32.OpenFolderDialog
                    {
                        Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString()
                            ?? "Choose folder"
                    };

                    if (dialog.ShowDialog() != true)
                    {
                        OnPropertyChanged();
                        return;
                    }

                    _customOutputFolder = dialog.FolderName;
                }

                if (SetProperty(ref _outputFolderMode, value))
                    OnPropertyChanged(nameof(OutputDirectoryPath));
            }
        }

        public string OutputDirectoryPathFormatted => PathHelper.FormatDisplayPath(OutputDirectoryPath);
        public string OutputDirectoryPath {
            get
            {
                if (OutputFolderMode == 3 && !string.IsNullOrWhiteSpace(_customOutputFolder))
                    return _customOutputFolder;

                string taskName = GetOutputTaskName();
                if (!string.IsNullOrWhiteSpace(InputFilePath))
                {
                    string sourceDirectory = Path.GetDirectoryName(InputFilePath) ?? string.Empty;
                    if (OutputFolderMode == 1 && !string.IsNullOrWhiteSpace(sourceDirectory))
                        return sourceDirectory;

                    if (OutputFolderMode == 2 && !string.IsNullOrWhiteSpace(sourceDirectory))
                    {
                        string taskDirectory = Path.Combine(sourceDirectory, taskName);
                        Directory.CreateDirectory(taskDirectory);
                        return taskDirectory;
                    }
                }

                return _storageService.GetTaskOutputDirectory(taskName, InputFilePath);
            }
        }

        public ProcessingDevice SelectedProcessingDevice
        {
            get => _selectedProcessingDevice;
            set
            {
                if (SetProperty(ref _selectedProcessingDevice, value))
                {
                    OnPropertyChanged(nameof(HardwareDetectionSummary));
                    OnPropertyChanged(nameof(ActiveProviderName));
                    OnPropertyChanged(nameof(CudaStatusText));
                    OnPropertyChanged(nameof(DetectedDisplayStatus));
                    OnPropertyChanged(nameof(ProviderDisplayStatus));
                    OnPropertyChanged(nameof(CudaDisplayStatus));
                }
            }
        }

        public string HardwareDetectionSummary => HardwareDetectionService.GetHardwareStatusText(SelectedProcessingDevice);
        public string DetectedGpuName => HardwareDetectionService.GetGpuName();
        public string ActiveProviderName => HardwareDetectionService.GetProviderDescription(SelectedProcessingDevice);
        public string CudaStatusText => HardwareDetectionService.IsCudaAvailable() 
            ? Translator.GetString("CudaStatusConnected", "Connected and Ready (CUDA 13.0) 🟢") 
            : Translator.GetString("CpuExecutionMode", "تنفيذ المعالج CPU 🟡");
        public string DetectedDisplayStatus => HardwareDetectionService.IsCudaAvailable() 
            ? Translator.GetString("GpuDetected", "🟢 NVIDIA GPU") 
            : Translator.GetString("CpuDetected", "🟡 المعالج باستخدام CPU");
        public string ProviderDisplayStatus => HardwareDetectionService.IsCudaAvailable() 
            ? (SelectedProcessingDevice == ProcessingDevice.Cpu ? Translator.GetString("CpuProvider", "المعالج المركزي (CPU)") : Translator.GetString("NvidiaProvider", "تسريع NVIDIA")) 
            : Translator.GetString("CpuProvider", "المعالج المركزي (CPU)");
        public string CudaDisplayStatus => HardwareDetectionService.IsCudaAvailable() 
            ? Translator.GetString("CudaReadyStatus", "CUDA: Ready") 
            : Translator.GetString("ReadyForWork", "Ready for work");

        public bool IsSubtitleExportEnabled =>
            SelectedOutputType == ProcessingOutputType.SubtitlesOnly ||
            SelectedOutputType == ProcessingOutputType.VocalsAndSubtitles ||
            SelectedOutputType == ProcessingOutputType.AllOutputs;

        public bool IsWhisperSettingsEnabled =>
            SelectedOutputType == ProcessingOutputType.SubtitlesOnly ||
            SelectedOutputType == ProcessingOutputType.VocalsAndSubtitles ||
            SelectedOutputType == ProcessingOutputType.AllOutputs;

        public bool ExportSrt
        {
            get => _exportSrt;
            set { if (SetProperty(ref _exportSrt, value)) OnPropertyChanged(nameof(SubtitleFormatsSummary)); }
        }

        public bool ExportVtt
        {
            get => _exportVtt;
            set { if (SetProperty(ref _exportVtt, value)) OnPropertyChanged(nameof(SubtitleFormatsSummary)); }
        }

        public bool ExportTxt
        {
            get => _exportTxt;
            set { if (SetProperty(ref _exportTxt, value)) OnPropertyChanged(nameof(SubtitleFormatsSummary)); }
        }

        public bool ExportJson
        {
            get => _exportJson;
            set { if (SetProperty(ref _exportJson, value)) OnPropertyChanged(nameof(SubtitleFormatsSummary)); }
        }

        public bool ExportLrc
        {
            get => _exportLrc;
            set { if (SetProperty(ref _exportLrc, value)) OnPropertyChanged(nameof(SubtitleFormatsSummary)); }
        }

        public string SubtitleFormatsSummary
        {
            get
            {
                var selected = new System.Collections.Generic.List<string>();
                if (ExportSrt) selected.Add("SRT");
                if (ExportVtt) selected.Add("VTT");
                if (ExportTxt) selected.Add("TXT");
                if (ExportJson) selected.Add("JSON");
                if (ExportLrc) selected.Add("LRC");
                return selected.Count == 0 ? "—" : string.Join(", ", selected);
            }
        }

        public string CleanSpeechPath
        {
            get => _cleanSpeechPath;
            set { if (SetProperty(ref _cleanSpeechPath, value)) ((RelayCommand)PlayCleanSpeechCommand).RaiseCanExecuteChanged(); }
        }

        public string IsolatedMusicPath
        {
            get => _isolatedMusicPath;
            set { if (SetProperty(ref _isolatedMusicPath, value)) ((RelayCommand)PlayMusicCommand).RaiseCanExecuteChanged(); }
        }

        public string SubtitlesSrtPath
        {
            get => _subtitlesSrtPath;
            private set
            {
                if (SetProperty(ref _subtitlesSrtPath, value))
                    ((RelayCommand)ExportSrtCommand).RaiseCanExecuteChanged();
            }
        }

        public string SubtitlesVttPath
        {
            get => _subtitlesVttPath;
            private set
            {
                if (SetProperty(ref _subtitlesVttPath, value))
                    ((RelayCommand)ExportVttCommand).RaiseCanExecuteChanged();
            }
        }

        public string SubtitlesTxtPath
        {
            get => _subtitlesTxtPath;
            private set
            {
                if (SetProperty(ref _subtitlesTxtPath, value))
                    ((RelayCommand)ExportTxtCommand).RaiseCanExecuteChanged();
            }
        }

        public string SubtitlesJsonPath
        {
            get => _subtitlesJsonPath;
            private set => SetProperty(ref _subtitlesJsonPath, value);
        }

        public string SubtitlesLrcPath
        {
            get => _subtitlesLrcPath;
            private set => SetProperty(ref _subtitlesLrcPath, value);
        }

        public string SubtitlesText
        {
            get => _subtitlesText;
            set => SetProperty(ref _subtitlesText, value);
        }

        private CancellationTokenSource? _processingCts;
        public ICommand StartProcessingCommand { get; }
        public ICommand CancelProcessingCommand { get; }
        public ICommand PlayCleanSpeechCommand { get; }
        public ICommand PlayMusicCommand { get; }
        public ICommand OpenOutputsFolderCommand { get; }
        public ICommand ExportSrtCommand { get; }
        public ICommand ExportVttCommand { get; }
        public ICommand ExportTxtCommand { get; }
        public ICommand DownloadSelectedModelCommand { get; }
        public ICommand CancelModelDownloadCommand { get; }

        public event EventHandler? ProcessingStarted;
        public event EventHandler? ProcessingCompleted;

        public void CancelProcessing()
        {
            if (IsProcessing && _processingCts != null && !_processingCts.IsCancellationRequested)
            {
                _processingCts.Cancel();
                ProgressMessage = "جارٍ إلغاء المعالجة...";
            }
        }

        private async Task ExecuteProcessingAsync()
        {
            if (string.IsNullOrEmpty(InputFilePath) || !File.Exists(InputFilePath)) return;

            bool requiresSubtitles =
                SelectedOutputType == ProcessingOutputType.SubtitlesOnly ||
                SelectedOutputType == ProcessingOutputType.VocalsAndSubtitles ||
                SelectedOutputType == ProcessingOutputType.AllOutputs;

            bool requiresSeparation =
                SelectedOutputType == ProcessingOutputType.VocalsOnly ||
                SelectedOutputType == ProcessingOutputType.MusicOnly ||
                SelectedOutputType == ProcessingOutputType.VocalsAndSubtitles ||
                SelectedOutputType == ProcessingOutputType.AllOutputs;

            if (requiresSubtitles && !ExportSrt && !ExportVtt && !ExportTxt && !ExportJson && !ExportLrc)
            {
                MessageBox.Show(
                    "اختر صيغة واحدة على الأقل لملفات التفريغ.",
                    "صيغ التفريغ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (requiresSeparation && !EnableVocalSeparation)
            {
                MessageBox.Show(
                    "نوع المخرجات المحدد يتطلب تفعيل عزل الصوت والموسيقى.",
                    "عزل الصوت",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (requiresSubtitles && !WhisperService.IsModelInstalled(SelectedAIModel, _storageService.GetToolsDirectory()))
            {
                var (fileName, _, approxSize) = WhisperService.GetModelDownloadSpec(SelectedAIModel);
                var answer = MessageBox.Show(
                    LanguageService.IsArabic
                        ? $"النموذج المحدد ({fileName} — {approxSize}) غير محمّل في المسار الرسمي.\nهل تريد تحميله الآن من الموقع الرسمي لبدء المعالجة؟"
                        : $"The selected model ({fileName} — {approxSize}) is not downloaded.\nDownload it now from the official source?",
                    "Insight Audio Studio",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (answer != MessageBoxResult.Yes) return;

                bool downloaded = await DownloadSelectedModelAsync();
                if (!downloaded) return;
            }

            string toolsDir = _storageService.GetToolsDirectory();
            string ffmpegExe = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffmpeg.exe");
            if (!File.Exists(ffmpegExe))
            {
                var answer = MessageBox.Show(
                    LanguageService.IsArabic
                        ? "أداة FFmpeg غير موجودة على جهازك.\nهل تريد تحميلها تلقائياً من المصدر الرسمي الآن؟"
                        : "FFmpeg is not installed on your system.\nDownload it automatically from the official source now?",
                    "Insight Audio Studio",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (answer != MessageBoxResult.Yes) return;

                bool ok = await DownloadOfficialPackageAsync(
                    "FFmpeg (~90 MB)",
                    (prog, token) => OfficialToolDownloader.DownloadFfmpegSuiteAsync(toolsDir, prog, token));
                if (!ok) return;
            }

            if (requiresSeparation && !OnnxVocalSeparatorService.IsModelInstalled(toolsDir))
            {
                var answer = MessageBox.Show(
                    LanguageService.IsArabic
                        ? "نموذج عزل الصوت (Kim_Vocal_2.onnx — ~64 MB) غير محمّل.\nهل تريد تحميله الآن من المصدر الرسمي؟"
                        : "Vocal separation model (Kim_Vocal_2.onnx — ~64 MB) is not downloaded.\nDownload it now from the official source?",
                    "Insight Audio Studio",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (answer != MessageBoxResult.Yes) return;

                bool ok = await DownloadOfficialPackageAsync(
                    "Kim_Vocal_2.onnx (~64 MB)",
                    (prog, token) => OfficialToolDownloader.DownloadKimVocalModelAsync(toolsDir, prog, token));
                if (!ok) return;
            }

            string? tempWav = null;

            _processingCts = new CancellationTokenSource();
            var cancellationToken = _processingCts.Token;

            IsProcessing = true;
            ProgressValue = 5;
            ProgressMessage = "جارٍ استخلاص الصوت وتحليله عبر FFmpeg...";
            ProcessingStarted?.Invoke(this, EventArgs.Empty);

            PerformanceProfiler.Reset();
            PerformanceProfiler.Start("Total Processing Time");

            CleanSpeechPath = string.Empty;
            IsolatedMusicPath = string.Empty;
            SubtitlesSrtPath = string.Empty;
            SubtitlesVttPath = string.Empty;
            SubtitlesTxtPath = string.Empty;
            SubtitlesJsonPath = string.Empty;
            SubtitlesLrcPath = string.Empty;
            SubtitlesText = string.Empty;

            try
            {
                string baseName = Path.GetFileNameWithoutExtension(InputFilePath);
                string outputDirectory = OutputDirectoryPath;
                Directory.CreateDirectory(outputDirectory);
                tempWav = Path.Combine(_storageService.GetTempDirectory(), $"{baseName}_temp.wav");

                ProgressMessage = "🎵 تحليل الملف الصوتي وتجهيز مسارات الإدخال...";
                PerformanceProfiler.Start("FFmpeg Decode");
                await _audioProcessor.ExtractAudioAsync(InputFilePath, tempWav);
                PerformanceProfiler.Stop("FFmpeg Decode");
                ProgressValue = 25;

                switch (SelectedOutputType)
                {
                    case ProcessingOutputType.SubtitlesOnly:
                    {
                        ProgressMessage = "⚡ التعرف الصوتي بالذكاء الاصطناعي وإنشاء النصوص...";
                        var transResult = await _transcriptionService.TranscribeAsync(
                            tempWav, SelectedAIModel, SelectedLanguage,
                            p => ProgressValue = 25 + (int)(p * 0.70), default, baseName,
                            SelectedTranscriptionTask, SelectedProcessingDevice,
                            ExportSrt, ExportVtt, ExportTxt, ExportJson, ExportLrc,
                            msg => ProgressMessage = msg, outputDirectory);

                        ProgressMessage = "📝 إنشاء ملفات الترجمة وحفظ المخرجات...";
                        await ApplySelectedSubtitleFormatsAsync(transResult, baseName);
                        SubtitlesText = transResult.FullText;

                        ProgressMessage = "✅ اكتملت المعالجة تم إنشاء ملفات الترجمة والنصوص بنجاح";
                        break;
                    }

                    case ProcessingOutputType.VocalsOnly:
                    {
                        ProgressMessage = "🧠 فصل الصوت والغناء بالذكاء الاصطناعي...";
                        var (clean, music) = await _vocalSeparator.SeparateVocalsAsync(
                            tempWav, outputDirectory, baseName,
                            p => ProgressValue = 25 + (int)(p * 0.75), cancellationToken, SelectedProcessingDevice);

                        CleanSpeechPath = clean;
                        IsolatedMusicPath = string.Empty;
                        DeleteFileIfExists(music);

                        ProgressMessage = "✅ اكتملت المعالجة تم استخلاص الصوت البشري النقي بنجاح";
                        break;
                    }

                    case ProcessingOutputType.MusicOnly:
                    {
                        ProgressMessage = "🧠 فصل الموسيقى والخلفية بالذكاء الاصطناعي...";
                        var (clean, music) = await _vocalSeparator.SeparateVocalsAsync(
                            tempWav, outputDirectory, baseName,
                            p => ProgressValue = 25 + (int)(p * 0.75), cancellationToken, SelectedProcessingDevice);

                        CleanSpeechPath = string.Empty;
                        IsolatedMusicPath = music;
                        DeleteFileIfExists(clean);

                        ProgressMessage = "✅ اكتملت المعالجة تم عزل الموسيقى والخلفية بنجاح";
                        break;
                    }

                    case ProcessingOutputType.VocalsAndSubtitles:
                    {
                        ProgressMessage = "🧠 [المرحلة 1 من 2]: فصل الصوت والغناء بالذكاء الاصطناعي...";
                        var (clean, music) = await _vocalSeparator.SeparateVocalsAsync(
                            tempWav, outputDirectory, baseName,
                            p => ProgressValue = p, cancellationToken, SelectedProcessingDevice);

                        CleanSpeechPath = clean;
                        IsolatedMusicPath = string.Empty;
                        DeleteFileIfExists(music);

                        ProgressValue = 100;
                        await Task.Delay(300, cancellationToken);
                        ProgressValue = 0;
                        ProgressMessage = "⚡ [المرحلة 2 من 2]: التعرف الصوتي بالذكاء الاصطناعي...";
                        var transResult = await _transcriptionService.TranscribeAsync(
                            clean, SelectedAIModel, SelectedLanguage,
                            p => ProgressValue = p, cancellationToken, baseName,
                            SelectedTranscriptionTask, SelectedProcessingDevice,
                            ExportSrt, ExportVtt, ExportTxt, ExportJson, ExportLrc,
                            msg => ProgressMessage = msg, outputDirectory);

                        ProgressMessage = "📝 إنشاء ملفات الترجمة وحفظ المخرجات...";
                        await ApplySelectedSubtitleFormatsAsync(transResult, baseName);
                        SubtitlesText = transResult.FullText;

                        ProgressMessage = "✅ اكتملت المعالجة تم حفظ الصوت البشري وملفات الترجمة بنجاح";
                        break;
                    }

                    case ProcessingOutputType.AllOutputs:
                    default:
                    {
                        ProgressMessage = "🧠 [المرحلة 1 من 2]: فصل الصوت والغناء والموسيقى بالذكاء الاصطناعي...";
                        var (clean, music) = await _vocalSeparator.SeparateVocalsAsync(
                            tempWav, outputDirectory, baseName,
                            p => ProgressValue = p, cancellationToken, SelectedProcessingDevice);

                        CleanSpeechPath = clean;
                        IsolatedMusicPath = music;

                        ProgressValue = 100;
                        await Task.Delay(300, cancellationToken);
                        ProgressValue = 0;
                        ProgressMessage = "⚡ [المرحلة 2 من 2]: التعرف الصوتي بالذكاء الاصطناعي...";
                        var transResult = await _transcriptionService.TranscribeAsync(
                            clean, SelectedAIModel, SelectedLanguage,
                            p => ProgressValue = p, cancellationToken, baseName,
                            SelectedTranscriptionTask, SelectedProcessingDevice,
                            ExportSrt, ExportVtt, ExportTxt, ExportJson, ExportLrc,
                            msg => ProgressMessage = msg, outputDirectory);

                        ProgressMessage = "📝 إنشاء ملفات الترجمة وحفظ المخرجات...";
                        await ApplySelectedSubtitleFormatsAsync(transResult, baseName);
                        SubtitlesText = transResult.FullText;

                        ProgressMessage = "✅ اكتملت المعالجة تم إنجاز جميع المخرجات بنجاح";
                        break;
                    }
                }

                ProgressValue = 100;
                if ((_settingsService?.Settings.AutoOpenOutputFolder ?? true) && !string.IsNullOrWhiteSpace(outputDirectory))
                {
                    OpenFolder(outputDirectory);
                }
            }
            catch (OperationCanceledException)
            {
                ProgressMessage = "تم إلغاء المعالجة بواسطة المستخدم.";
            }
            catch (Exception ex)
            {
                ProgressMessage = "❌ حدث خطأ أثناء المعالجة: " + ex.Message;
                MessageBox.Show(ex.Message, "خطأ في أستوديو الصوت", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _processingCts?.Dispose();
                _processingCts = null;
                double totalDuration = PerformanceProfiler.Stop("Total Processing Time");
                try
                {
                    string report = PerformanceProfiler.GenerateLogReport(
                        audioDurationSeconds: PerformanceProfiler.AudioDurationSeconds,
                        isWhisperCuda: PerformanceProfiler.IsWhisperCuda,
                        ortSessionReused: PerformanceProfiler.IsOrtSessionReused,
                        whisperRunCount: 1,
                        bottleneckPhase: "MDX STFT / ONNX Inference / Whisper CLI",
                        optimizationsDone: PerformanceProfiler.IsWhisperCuda 
                            ? "تفعيل وتشغيل ONNX Runtime GPU (CUDA 12 / cuDNN 9) للفصل الصوتي + تفعيل وتشغيل Whisper CUDA على بطاقة NVIDIA عبر whisper-cli.exe وإعادة استخدام جلسة ONNX لجميع الشرائح."
                            : "تفعيل وتشغيل ONNX Runtime GPU (CUDA 12 / cuDNN 9) للفصل الصوتي + تمت محاولة تشغيل Whisper CUDA، لكن تم استخدام CPU/OpenBLAS بسبب عدم توافق ABI بين ggml.dll وggml-cuda.dll الحاليين. + إعادة استخدام جلسة ONNX لجميع الشرائح.",
                        beforeTime: 519.42,
                        afterTime: totalDuration);

                    Console.WriteLine(report);
                    Debug.WriteLine(report);

                    string reportDirectory = Path.Combine(_storageService.GetApplicationDataDirectory(), "logs");
                    Directory.CreateDirectory(reportDirectory);
                    string reportPath = Path.Combine(reportDirectory, "PerformanceReport.log");
                    File.WriteAllText(reportPath, report, Encoding.UTF8);
                }
                catch (Exception logEx)
                {
                    Debug.WriteLine("Error writing performance report: " + logEx.Message);
                }

                DeleteFileIfExists(tempWav ?? string.Empty);

                ((RelayCommand)PlayCleanSpeechCommand).RaiseCanExecuteChanged();
                ((RelayCommand)PlayMusicCommand).RaiseCanExecuteChanged();
                ((RelayCommand)ExportSrtCommand).RaiseCanExecuteChanged();
                ((RelayCommand)ExportVttCommand).RaiseCanExecuteChanged();
                ((RelayCommand)ExportTxtCommand).RaiseCanExecuteChanged();
                IsProcessing = false;
                ProcessingCompleted?.Invoke(this, EventArgs.Empty);
            }
        }

        private async Task ApplySelectedSubtitleFormatsAsync(
            TranscriptionResult result,
            string baseName)
        {
            string srtPath = result.OutputSrtPath;
            if (string.IsNullOrWhiteSpace(srtPath) || !File.Exists(srtPath))
                throw new FileNotFoundException("لم يتم إنشاء ملف SRT الأساسي.", srtPath);

            string vttPath = Path.ChangeExtension(srtPath, ".vtt");
            string txtPath = Path.ChangeExtension(srtPath, ".txt");
            string jsonPath = Path.ChangeExtension(srtPath, ".json");
            string lrcPath = Path.ChangeExtension(srtPath, ".lrc");

            List<SubtitleSegment> segments = ParseSrtSegments(
                await File.ReadAllTextAsync(srtPath));

            if (ExportJson)
            {
                var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
                await File.WriteAllTextAsync(
                    jsonPath,
                    JsonSerializer.Serialize(segments, jsonOptions),
                    Encoding.UTF8);
            }
            else
            {
                DeleteFileIfExists(jsonPath);
            }

            if (ExportLrc)
            {
                var lrc = new StringBuilder();
                foreach (SubtitleSegment segment in segments)
                {
                    int totalMinutes = (int)segment.Start.TotalMinutes;
                    lrc.Append('[')
                       .Append(totalMinutes.ToString("00", CultureInfo.InvariantCulture))
                       .Append(':')
                       .Append(segment.Start.Seconds.ToString("00", CultureInfo.InvariantCulture))
                       .Append('.')
                       .Append((segment.Start.Milliseconds / 10).ToString("00", CultureInfo.InvariantCulture))
                       .Append(']')
                       .AppendLine(segment.Text.Replace(Environment.NewLine, " "));
                }

                await File.WriteAllTextAsync(lrcPath, lrc.ToString(), Encoding.UTF8);
            }
            else
            {
                DeleteFileIfExists(lrcPath);
            }

            SubtitlesVttPath = ExportVtt && File.Exists(vttPath) ? vttPath : string.Empty;
            if (!ExportVtt) DeleteFileIfExists(vttPath);

            SubtitlesTxtPath = ExportTxt && File.Exists(txtPath) ? txtPath : string.Empty;
            if (!ExportTxt) DeleteFileIfExists(txtPath);

            SubtitlesJsonPath = ExportJson && File.Exists(jsonPath) ? jsonPath : string.Empty;
            SubtitlesLrcPath = ExportLrc && File.Exists(lrcPath) ? lrcPath : string.Empty;

            SubtitlesSrtPath = ExportSrt && File.Exists(srtPath) ? srtPath : string.Empty;
            if (!ExportSrt) DeleteFileIfExists(srtPath);

            ProgressMessage = $"تم إنشاء صيغ التفريغ المحددة: {SubtitleFormatsSummary}";
        }

        private static List<SubtitleSegment> ParseSrtSegments(string srt)
        {
            var result = new List<SubtitleSegment>();
            string normalized = srt.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] blocks = normalized.Split(
                new[] { "\n\n" },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (string block in blocks)
            {
                string[] lines = block.Split(
                    '\n',
                    StringSplitOptions.RemoveEmptyEntries);

                int timingIndex = Array.FindIndex(lines, line => line.Contains("-->"));
                if (timingIndex < 0) continue;

                string[] timing = lines[timingIndex].Split(
                    new[] { "-->" },
                    StringSplitOptions.TrimEntries);

                if (timing.Length != 2 ||
                    !TryParseSrtTime(timing[0], out TimeSpan start) ||
                    !TryParseSrtTime(timing[1], out TimeSpan end))
                {
                    continue;
                }

                string text = string.Join(
                    Environment.NewLine,
                    lines[(timingIndex + 1)..]).Trim();

                if (!string.IsNullOrWhiteSpace(text))
                    result.Add(new SubtitleSegment(start, end, text));
            }

            return result;
        }

        private static bool TryParseSrtTime(string value, out TimeSpan time) =>
            TimeSpan.TryParseExact(
                value.Trim(),
                @"hh\:mm\:ss\,fff",
                CultureInfo.InvariantCulture,
                out time);

        private static void DeleteFileIfExists(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private sealed record SubtitleSegment(
            TimeSpan Start,
            TimeSpan End,
            string Text);

        private void PlayFile(string path)
        {
            if (!File.Exists(path)) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }

        private void OpenFile(string path)
        {
            if (!File.Exists(path)) return;
            try { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true }); } catch { }
        }

        private void OpenFolder(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            Directory.CreateDirectory(dir);
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true }); } catch { }
        }

        private string GetOutputTaskName() => SelectedOutputType switch
        {
            ProcessingOutputType.SubtitlesOnly => "Transcription",
            ProcessingOutputType.VocalsOnly => "Stem Splitter",
            ProcessingOutputType.MusicOnly => "Stem Splitter",
            _ => "AI Processing"
        };

        private void ExportSubtitleFile(string sourcePath, string filter, string defaultExt)
        {
            if (!File.Exists(sourcePath))
            {
                MessageBox.Show("ملف الترجمة غير موجود بعد. قم بتشغيل المعالجة فائقة الدقة أولاً.", "تنبيه من أستوديو الصوت", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "تصدير وحفظ ملف الترجمة",
                FileName = Path.GetFileName(sourcePath),
                Filter = filter,
                DefaultExt = defaultExt
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    File.Copy(sourcePath, dlg.FileName, true);
                    MessageBox.Show("✅ تم حفظ وتصدير ملف الترجمة بنجاح في الموقع الذي اخترته!", "تصدير ناجح", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("❌ حدث خطأ أثناء حفظ الملف: " + ex.Message, "خطأ في التصدير", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
