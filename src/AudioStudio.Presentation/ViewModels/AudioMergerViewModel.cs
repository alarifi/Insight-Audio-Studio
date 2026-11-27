using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

namespace AudioStudio.Core.Models
{
    public class AudioMergeItem
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName => Path.GetFileName(FilePath);
        public string Format => Path.GetExtension(FilePath).ToUpperInvariant().TrimStart('.');
        public double DurationSeconds { get; set; }

        public double SizeMb
        {
            get
            {
                try
                {
                    return File.Exists(FilePath)
                        ? new FileInfo(FilePath).Length / 1024.0 / 1024.0
                        : 0;
                }
                catch (IOException)
                {
                    return 0;
                }
                catch (UnauthorizedAccessException)
                {
                    return 0;
                }
            }
        }

        public string FormattedDuration => TimeSpan.FromSeconds(DurationSeconds).ToString("hh\\:mm\\:ss\\.fff");
        public string FormattedSize => $"{SizeMb:F1} MB";
    }
}

namespace AudioStudio.Presentation.ViewModels
{
    public class AudioMergerViewModel : ViewModelBase
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private string _selectedFormat = "MP3";
        private int _selectedBitrate = 320;
        private bool _isConverting;
        private bool _isAddingFiles;
        private string _statusText = string.Empty;
        private int _progressValue;
        private bool _isProgressIndeterminate;
        private CancellationTokenSource? _mergeCts;

        private int _outputFolderMode;
        private string _customOutputFolder = string.Empty;
        private string _outputFileName = "Merged_Audio";

        private int _selectedProcessingDeviceIndex;

        private bool _crossfade;
        private bool _normalize = true;
        private bool _removeSilence;
        private bool _keepQuality = true;

        public ObservableCollection<AudioMergeItem> MergeItems { get; } = new();
        public ObservableCollection<OperationLogItem> OperationsLog { get; } = new();

        public AudioMergerViewModel(IAudioProcessorService audioProcessor, IStorageService storageService, ISettingsService? settingsService = null)
        {
            _audioProcessor = audioProcessor;
            _storageService = storageService;
            _settingsService = settingsService;

            MergeCommand = new RelayCommand(
                async _ => await MergeAsync(),
                _ => !IsBusy && MergeItems.Count > 1);
            OpenOutputCommand = new RelayCommand(
                _ => OpenFile(OutputDirectoryPath),
                _ => !IsConverting && Directory.Exists(OutputDirectoryPath));
            BrowseCommand = new RelayCommand(
                _ => BrowseAndSelectFiles(),
                _ => !IsBusy);
            ClearSelectionCommand = new RelayCommand(
                _ => ClearSelection(),
                _ => !IsBusy && MergeItems.Count > 0);
            ClearLogCommand = new RelayCommand(
                _ => OperationsLog.Clear(),
                _ => true);
            CancelMergeCommand = new RelayCommand(
                _ => CancelMerge(),
                _ => IsConverting && _mergeCts is { IsCancellationRequested: false });

            MoveUpCommand = new RelayCommand(
                param => MoveItemUp(param as AudioMergeItem),
                param => !IsBusy &&
                    param is AudioMergeItem item &&
                    MergeItems.IndexOf(item) > 0);
            MoveDownCommand = new RelayCommand(
                param => MoveItemDown(param as AudioMergeItem),
                param => !IsBusy &&
                    param is AudioMergeItem item &&
                    MergeItems.IndexOf(item) >= 0 &&
                    MergeItems.IndexOf(item) < MergeItems.Count - 1);
            RemoveItemCommand = new RelayCommand(
                param => RemoveItem(param as AudioMergeItem),
                param => !IsBusy &&
                    param is AudioMergeItem item &&
                    MergeItems.Contains(item));

            StatusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";
            OperationsLog.Add(new OperationLogItem
            {
                Message = LanguageService.IsArabic ? "محرك الدمج جاهز" : "Merge engine ready",
                Time = DateTime.Now.ToString("HH:mm:ss"),
                IsSuccess = true
            });

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsBusy)
                {
                    StatusText = Localize("MergerReady", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                }
                OnPropertyChanged(nameof(DetectedDisplayStatus));
                OnPropertyChanged(nameof(CudaDisplayStatus));
            };
        }

        private bool IsBusy => IsConverting || _isAddingFiles;

        private void MoveItemUp(AudioMergeItem? item)
        {
            if (IsBusy || item == null) return;

            int index = MergeItems.IndexOf(item);
            if (index > 0)
            {
                MergeItems.Move(index, index - 1);
                NotifyPresentationProperties();
            }
        }

        private void MoveItemDown(AudioMergeItem? item)
        {
            if (IsBusy || item == null) return;

            int index = MergeItems.IndexOf(item);
            if (index >= 0 && index < MergeItems.Count - 1)
            {
                MergeItems.Move(index, index + 1);
                NotifyPresentationProperties();
            }
        }

        private void RemoveItem(AudioMergeItem? item)
        {
            if (IsBusy || item == null || !MergeItems.Contains(item)) return;

            MergeItems.Remove(item);
            NotifyPresentationProperties();
        }

        public async Task AddFilesAsync(string[] files)
        {
            if (IsBusy || files.Length == 0) return;

            _isAddingFiles = true;
            StatusText = Localize("MergerAddingFiles", "Adding files…");
            RefreshCommandStates();

            try
            {
                foreach (string file in files)
                {
                    if (!File.Exists(file) ||
                        MergeItems.Any(item =>
                            string.Equals(
                                item.FilePath,
                                file,
                                StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    try
                    {
                        AudioStreamInfo info = await _audioProcessor.GetStreamInfoAsync(file);
                        MergeItems.Add(new AudioMergeItem
                        {
                            FilePath = file,
                            DurationSeconds = info.DurationSeconds
                        });
                    }
                    catch
                    {
                        // Unsupported or unreadable media files are skipped.
                    }
                }
            }
            finally
            {
                _isAddingFiles = false;
                StatusText = MergeItems.Count > 0
                    ? Localize("MergerFilesReady", "Files ready")
                    : Localize("MergerReady", "Ready");
                NotifyPresentationProperties();
            }
        }

        private void ClearSelection()
        {
            if (IsBusy) return;

            MergeItems.Clear();
            StatusText = Localize("MergerReady", "Ready");
            NotifyPresentationProperties();
        }

        private void NotifyPresentationProperties()
        {
            RefreshCommandStates();
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(TotalFilesCount));
            OnPropertyChanged(nameof(TotalDurationFormatted));
            OnPropertyChanged(nameof(TotalSizeFormatted));
            OnPropertyChanged(nameof(OutputDirectoryPath));
        }

        private void RefreshCommandStates()
        {
            ((RelayCommand)MergeCommand).RaiseCanExecuteChanged();
            ((RelayCommand)OpenOutputCommand).RaiseCanExecuteChanged();
            ((RelayCommand)BrowseCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ClearSelectionCommand).RaiseCanExecuteChanged();
            ((RelayCommand)CancelMergeCommand).RaiseCanExecuteChanged();
            ((RelayCommand)MoveUpCommand).RaiseCanExecuteChanged();
            ((RelayCommand)MoveDownCommand).RaiseCanExecuteChanged();
            ((RelayCommand)RemoveItemCommand).RaiseCanExecuteChanged();
        }

        public bool HasSelectedFile => MergeItems.Count > 0;

        public string SelectedFormat
        {
            get => _selectedFormat;
            set => SetProperty(ref _selectedFormat, value);
        }

        public int SelectedBitrate
        {
            get => _selectedBitrate;
            set => SetProperty(ref _selectedBitrate, value);
        }

        public bool IsConverting
        {
            get => _isConverting;
            private set
            {
                if (SetProperty(ref _isConverting, value))
                {
                    RefreshCommandStates();
                }
            }
        }

        public bool IsProgressIndeterminate
        {
            get => _isProgressIndeterminate;
            private set => SetProperty(ref _isProgressIndeterminate, value);
        }

        public string StatusText
        {
            get => _statusText;
            private set => SetProperty(ref _statusText, value);
        }

        public int ProgressValue
        {
            get => _progressValue;
            private set => SetProperty(ref _progressValue, value);
        }

        public int SelectedProcessingDeviceIndex
        {
            get => _selectedProcessingDeviceIndex;
            set
            {
                if (SetProperty(ref _selectedProcessingDeviceIndex, value))
                {
                    OnPropertyChanged(nameof(DetectedDisplayStatus));
                    OnPropertyChanged(nameof(CudaDisplayStatus));
                }
            }
        }

        public ProcessingDevice SelectedProcessingDevice =>
            (ProcessingDevice)_selectedProcessingDeviceIndex;

        public string DetectedDisplayStatus =>
            HardwareDetectionService.IsCudaAvailable()
                ? Translator.GetString("GpuDetected", "🟢 NVIDIA GPU")
                : Translator.GetString("CpuDetected", "🟡 المعالج باستخدام CPU");

        public string CudaDisplayStatus =>
            HardwareDetectionService.IsCudaAvailable()
                ? Translator.GetString("CudaReadyStatus", "CUDA: Ready")
                : Translator.GetString("ReadyForWork", "Ready for work");

        public string OutputFileName
        {
            get => _outputFileName;
            set => SetProperty(ref _outputFileName, value);
        }

        public int OutputFolderMode
        {
            get => _outputFolderMode;
            set
            {
                if (!SetProperty(ref _outputFolderMode, value)) return;

                if (value == 3)
                {
                    var dialog = new Microsoft.Win32.OpenFolderDialog
                    {
                        Title = Localize("CommonChooseFolder", "Choose folder")
                    };

                    if (dialog.ShowDialog() == true)
                    {
                        _customOutputFolder = dialog.FolderName;
                    }
                    else if (string.IsNullOrEmpty(_customOutputFolder))
                    {
                        OutputFolderMode = 0;
                    }
                }

                OnPropertyChanged(nameof(OutputDirectoryPath));
                RefreshCommandStates();
            }
        }

        public string OutputDirectoryPathFormatted => PathHelper.FormatDisplayPath(OutputDirectoryPath);
        public string OutputDirectoryPath {
            get
            {
                if (OutputFolderMode == 3 &&
                    !string.IsNullOrEmpty(_customOutputFolder))
                {
                    return _customOutputFolder;
                }

                if (MergeItems.Count > 0)
                {
                    string firstFileDirectory =
                        Path.GetDirectoryName(MergeItems[0].FilePath) ?? string.Empty;

                    if (OutputFolderMode == 1 &&
                        !string.IsNullOrEmpty(firstFileDirectory))
                    {
                        return firstFileDirectory;
                    }

                    if (OutputFolderMode == 2 &&
                        !string.IsNullOrEmpty(firstFileDirectory))
                    {
                        return Path.Combine(firstFileDirectory, "Merged");
                    }
                }

                return _storageService.GetTaskOutputDirectory("Audio Merger");
            }
        }

        public int TotalFilesCount => MergeItems.Count;

        public string TotalDurationFormatted
        {
            get
            {
                double total = MergeItems.Sum(item => item.DurationSeconds);
                return TimeSpan.FromSeconds(total).ToString("hh\\:mm\\:ss\\.fff");
            }
        }

        public string TotalSizeFormatted
        {
            get
            {
                double total = MergeItems.Sum(item => item.SizeMb);
                return $"{total:F1} MB";
            }
        }

        public bool Crossfade
        {
            get => _crossfade;
            set => SetProperty(ref _crossfade, value);
        }

        public bool Normalize
        {
            get => _normalize;
            set => SetProperty(ref _normalize, value);
        }

        public bool RemoveSilence
        {
            get => _removeSilence;
            set => SetProperty(ref _removeSilence, value);
        }

        public bool KeepQuality
        {
            get => _keepQuality;
            set => SetProperty(ref _keepQuality, value);
        }

        public ICommand MergeCommand { get; }
        public ICommand OpenOutputCommand { get; }
        public ICommand BrowseCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand ClearLogCommand { get; }
        public ICommand CancelMergeCommand { get; }
        public ICommand MoveUpCommand { get; }
        public ICommand MoveDownCommand { get; }
        public ICommand RemoveItemCommand { get; }

        private void BrowseAndSelectFiles()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = Localize("MergerBrowseTitle", "Select audio files"),
                Filter =
                    "Media Files (*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov)|" +
                    "*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov|" +
                    "All Files (*.*)|*.*",
                Multiselect = true
            };

            if (dialog.ShowDialog() == true)
            {
                _ = AddFilesAsync(dialog.FileNames);
            }
        }

        private void CancelMerge()
        {
            if (_mergeCts is not { IsCancellationRequested: false } cancellationSource)
            {
                return;
            }

            StatusText = Localize("MergerCancelling", "Cancelling…");
            cancellationSource.Cancel();
            RefreshCommandStates();
        }

        private async Task MergeAsync()
        {
            if (IsBusy || MergeItems.Count < 2) return;

            string partialOutputPath = string.Empty;
            var cancellationSource = new CancellationTokenSource();
            _mergeCts = cancellationSource;
            IsConverting = true;
            IsProgressIndeterminate = true;
            ProgressValue = 0;

            try
            {
                string outputDirectory = OutputDirectoryPath;
                string baseName = SanitizeOutputFileName(OutputFileName);
                string extension = SelectedFormat.ToLowerInvariant();
                string outputPath =
                    Path.Combine(outputDirectory, $"{baseName}.{extension}");

                Directory.CreateDirectory(outputDirectory);

                int counter = 1;
                while (File.Exists(outputPath))
                {
                    outputPath = Path.Combine(
                        outputDirectory,
                        $"{baseName}_{counter}.{extension}");
                    counter++;
                }

                string finalBaseName = Path.GetFileNameWithoutExtension(outputPath);
                partialOutputPath = Path.Combine(
                    outputDirectory,
                    $"{finalBaseName}.{Guid.NewGuid():N}.partial.{extension}");

                StatusText =
                    $"{Localize("MergerMerging", "Merging…")} ({MergeItems.Count})";

                var paths = MergeItems
                    .Select(item => item.FilePath)
                    .ToList();

                await _audioProcessor.MergeAudioAsync(
                    paths,
                    partialOutputPath,
                    extension,
                    SelectedBitrate,
                    Normalize,
                    cancellationSource.Token);

                cancellationSource.Token.ThrowIfCancellationRequested();
                if (!File.Exists(partialOutputPath))
                {
                    throw new InvalidOperationException(
                        Localize(
                            "MergerOutputMissing",
                            "The merged output file was not created."));
                }

                File.Move(partialOutputPath, outputPath);
                partialOutputPath = string.Empty;
                IsProgressIndeterminate = false;
                ProgressValue = 100;

                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message =
                        $"{Localize("MergerCompleted", "Merge completed")}: " +
                        Path.GetFileName(outputPath),
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    IsSuccess = true
                });

                StatusText = Localize("MergerCompleted", "Merge completed");
                OnPropertyChanged(nameof(OutputDirectoryPath));

                if ((_settingsService?.Settings.AutoOpenOutputFolder ?? true) && !string.IsNullOrWhiteSpace(outputDirectory))
                {
                    ShellHelper.OpenFolder(outputDirectory);
                }
            }
            catch (OperationCanceledException)
            {
                DeleteIfExists(partialOutputPath);
                StatusText = Localize("MergerCancelled", "Cancelled");
                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message = Localize(
                        "MergerOperationCancelled",
                        "Merge operation cancelled"),
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    IsSuccess = false
                });
                ProgressValue = 0;
            }
            catch (Exception ex)
            {
                DeleteIfExists(partialOutputPath);
                string failedText = Localize("MergerFailed", "Merge failed");
                StatusText = failedText;
                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message = $"{failedText}: {ex.Message}",
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    IsSuccess = false
                });

                MessageBox.Show(
                    ex.Message,
                    Localize("MergerErrorTitle", "Merge error"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                DeleteIfExists(partialOutputPath);
                IsProgressIndeterminate = false;

                if (ReferenceEquals(_mergeCts, cancellationSource))
                {
                    _mergeCts = null;
                }

                cancellationSource.Dispose();
                IsConverting = false;
                NotifyPresentationProperties();
            }
        }

        private static string Localize(string key, string fallback)
        {
            return Application.Current?.TryFindResource(key)?.ToString() ?? fallback;
        }

        private static string SanitizeOutputFileName(string? value)
        {
            string result =
                string.IsNullOrWhiteSpace(value) ? "Merged_Audio" : value.Trim();
            string fileName = Path.GetFileName(result) ?? result;
            result = Path.GetFileNameWithoutExtension(fileName) ?? fileName;

            foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
            {
                result = result.Replace(invalidCharacter, '_');
            }

            result = result.Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(result))
            {
                result = "Merged_Audio";
            }

            const int maxLength = 80;
            return result.Length <= maxLength
                ? result
                : result[..maxLength].TrimEnd();
        }

        private static void DeleteIfExists(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // Cleanup must not replace the original merge result.
            }
            catch (UnauthorizedAccessException)
            {
                // Cleanup must not replace the original merge result.
            }
        }

        private static void OpenFile(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Process.Start("explorer.exe", path);
                }
            }
            catch
            {
                // Opening Explorer is a convenience action and must not crash the app.
            }
        }
    }
}
