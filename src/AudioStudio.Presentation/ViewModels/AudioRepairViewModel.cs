using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class AudioRepairViewModel : ViewModelBase
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private bool _isRepairing = false;
        private string _statusText = string.Empty;
        
        // Cancellation
        private System.Threading.CancellationTokenSource? _cancellationTokenSource;
        public event EventHandler? SelectionCleared;
        
        // Output Directory handling
        private string _outputDirectoryPath;
        private string _outputFolderMode = "Default";
        private string _customOutputFolder = string.Empty;
        
        // Settings
        private bool _deepRepair = false; // False = Quick Remux, True = Deep Re-encode
        private bool _sanitizeFileName = true; // Fix weird characters

        public ObservableCollection<string> InputFiles { get; } = new ObservableCollection<string>();
        public ObservableCollection<OperationLogItem> OperationsLog { get; } = new ObservableCollection<OperationLogItem>();

        public AudioRepairViewModel(IAudioProcessorService audioProcessor, IStorageService storageService, ISettingsService? settingsService = null)
        {
            _audioProcessor = audioProcessor;
            _storageService = storageService;
            _settingsService = settingsService;

            // Default output directory is inside the app's root folder under "Audio Repair"
            _outputDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Insight Audio Studio", "Audio Repair");
            if (!Directory.Exists(_outputDirectoryPath)) Directory.CreateDirectory(_outputDirectoryPath);
            _customOutputFolder = _outputDirectoryPath;

            _statusText = Translator.GetString("StatusReadyBadge", "جاهز للعمل");

            RepairCommand = new RelayCommand(async _ => await RepairAsync(), _ => !IsRepairing && InputFiles.Count > 0);
            CancelCommand = new RelayCommand(_ => Cancel(), _ => IsRepairing);
            OpenOutputCommand = new RelayCommand(_ => OpenCurrentOutputFolder(), _ => !string.IsNullOrWhiteSpace(OutputFolderPathDisplay));
            BrowseCommand = new RelayCommand(_ => BrowseAndSelectFile());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelection(), _ => InputFiles.Count > 0);
            ClearLogCommand = new RelayCommand(_ => OperationsLog.Clear(), _ => OperationsLog.Count > 0);

            OperationsLog.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasOperationsLog));
                ((RelayCommand)ClearLogCommand).RaiseCanExecuteChanged();
            };

            LanguageService.LanguageChanged += OnLanguageChanged;
        }

        private void OnLanguageChanged(string langCode)
        {
            if (!IsRepairing)
            {
                StatusText = Translator.GetString("StatusReadyBadge", "جاهز للعمل");
            }
            NotifyPresentationProperties();
        }

        public void AddFiles(string[] paths)
        {
            if (IsRepairing) return;

            var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".mp3", ".wav", ".m4a", ".flac", ".aac", ".ogg", ".wma", ".mkv", ".mp4", ".avi", ".mov"
            };

            var normalized = paths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .SelectMany(path =>
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            return Directory.GetFiles(path, "*.*", SearchOption.AllDirectories)
                                .Where(file => supportedExtensions.Contains(Path.GetExtension(file)));
                        }
                        catch
                        {
                            return Array.Empty<string>();
                        }
                    }

                    if (File.Exists(path) && supportedExtensions.Contains(Path.GetExtension(path)))
                        return new[] { path };

                    return Array.Empty<string>();
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (normalized.Length == 0) return;

            // A new drop/file-picker selection starts a new repair batch.
            // This keeps the drop-zone count and the processing list in one source of truth.
            InputFiles.Clear();
            foreach (var file in normalized)
                InputFiles.Add(file);

            StatusText = Translator.GetString("StatusReadyBadge", "جاهز للعمل");
            NotifyPresentationProperties();
        }

        private void ClearSelection()
        {
            InputFiles.Clear();
            StatusText = Translator.GetString("StatusReadyBadge", "جاهز للعمل");
            NotifyPresentationProperties();
            SelectionCleared?.Invoke(this, EventArgs.Empty);
        }

        private void NotifyPresentationProperties()
        {
            ((RelayCommand)RepairCommand).RaiseCanExecuteChanged();
            ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ClearSelectionCommand).RaiseCanExecuteChanged();
            ((RelayCommand)OpenOutputCommand).RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFileName));
            OnPropertyChanged(nameof(DropZoneText));
            OnPropertyChanged(nameof(TotalFilesCount));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(OutputFolderPathDisplay));
            OnPropertyChanged(nameof(OutputFolderPathDisplayFormatted));
            OnPropertyChanged(nameof(HasOperationsLog));
        }

        public bool IsRepairing
        {
            get => _isRepairing;
            set
            {
                if (SetProperty(ref _isRepairing, value))
                {
                    ((RelayCommand)RepairCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public bool DeepRepair { get => _deepRepair; set => SetProperty(ref _deepRepair, value); }
        public bool SanitizeFileName { get => _sanitizeFileName; set => SetProperty(ref _sanitizeFileName, value); }

        public int OutputFolderModeIndex
        {
            get => _outputFolderMode == "Default" ? 0 :
                   _outputFolderMode == "SourceDir" ? 1 :
                   _outputFolderMode == "SubDir" ? 2 : 3;
            set
            {
                int requestedMode = value;
                if (requestedMode == 3 && !TrySelectCustomOutputFolder())
                {
                    OnPropertyChanged(nameof(OutputFolderModeIndex));
                    return;
                }

                _outputFolderMode = requestedMode switch
                {
                    0 => "Default",
                    1 => "SourceDir",
                    2 => "SubDir",
                    _ => "Custom"
                };

                OnPropertyChanged();
                OnPropertyChanged(nameof(OutputFolderPathDisplay));
                ((RelayCommand)OpenOutputCommand).RaiseCanExecuteChanged();
            }
        }

        public string OutputFolderPathDisplay => GetOutputDirectoryPath(InputFiles.FirstOrDefault());
        public string OutputFolderPathDisplayFormatted => PathHelper.FormatDisplayPath(OutputFolderPathDisplay);

        public ICommand RepairCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand OpenOutputCommand { get; }
        public ICommand BrowseCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand ClearLogCommand { get; }

        public bool HasSelectedFile => InputFiles.Count > 0;
        public bool HasOperationsLog => OperationsLog.Count > 0;
        public string TotalFilesCount => InputFiles.Count.ToString();
        public string SelectedFileName => InputFiles.Count > 1 
            ? string.Format(Translator.GetString("SelectedFilesCountFormat", "تم تحديد {0} ملفات"), InputFiles.Count) 
            : (InputFiles.Count == 1 ? Path.GetFileName(InputFiles[0]) : "");
        public string DropZoneText => HasSelectedFile ? SelectedFileName : Translator.GetString("RepairDropZonePrompt", "اسحب وأفلت الملفات الصوتية التالفة هنا");

        private void Cancel()
        {
            if (IsRepairing && _cancellationTokenSource != null && !_cancellationTokenSource.IsCancellationRequested)
            {
                _cancellationTokenSource.Cancel();
                StatusText = Translator.GetString("StatusCancelling", "جارٍ الإلغاء...");
                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message = Translator.GetString("RepairCancelRequested", "تم إرسال طلب إلغاء عملية الإصلاح."),
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    StatusLabel = Translator.GetString("RepairLogCancelled", "إلغاء"),
                    IsSuccess = false
                });
            }
        }

        private async Task RepairAsync()
        {
            if (InputFiles.Count == 0) return;

            _cancellationTokenSource = new System.Threading.CancellationTokenSource();
            var token = _cancellationTokenSource.Token;
            IsRepairing = true;
            StatusText = Translator.GetString("StatusRepairing", "جاري الإصلاح...");
            int successCount = 0;
            bool wasCancelled = false;

            try
            {
                foreach (var file in InputFiles.ToList())
                {
                    if (token.IsCancellationRequested)
                    {
                        wasCancelled = true;
                        break;
                    }

                    string originalName = Path.GetFileNameWithoutExtension(file);
                    string finalName = originalName;

                    if (SanitizeFileName)
                    {
                        var invalidChars = Path.GetInvalidFileNameChars();
                        finalName = new string(originalName.Where(c => !invalidChars.Contains(c)).ToArray());
                        if (string.IsNullOrWhiteSpace(finalName)) finalName = "RepairedAudio_" + Guid.NewGuid().ToString("N").Substring(0, 5);
                    }

                    string outputDirectory = GetOutputDirectoryPath(file);
                    Directory.CreateDirectory(outputDirectory);
                    string outPath = Path.Combine(outputDirectory, $"{finalName}.mp3");

                    if (File.Exists(outPath))
                    {
                        outPath = Path.Combine(outputDirectory, $"{finalName}_{DateTime.Now.Ticks}.mp3");
                    }

                    StatusText = $"{Translator.GetString("StatusRepairingFile", "جاري إصلاح")}: {finalName}...";

                    try
                    {
                        await _audioProcessor.RepairAudioAsync(file, outPath, DeepRepair, token);
                        
                        OperationsLog.Insert(0, new OperationLogItem
                        {
                            FileName = Path.GetFileName(file),
                            Message = Translator.GetString("RepairLogSavedMp3", "تم الإصلاح والحفظ بصيغة MP3"),
                            Format = "MP3",
                            StatusLabel = Translator.GetString("RepairLogSuccess", "نجاح"),
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            IsSuccess = true
                        });
                        successCount++;
                    }
                    catch (OperationCanceledException)
                    {
                        wasCancelled = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        OperationsLog.Insert(0, new OperationLogItem
                        {
                            FileName = Path.GetFileName(file),
                            Message = ex.Message,
                            Format = "MP3",
                            StatusLabel = Translator.GetString("RepairLogFailed", "فشل"),
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            IsSuccess = false
                        });
                    }
                }
            }
            finally
            {
                IsRepairing = false;
                if (wasCancelled || token.IsCancellationRequested)
                {
                    StatusText = Translator.GetString("StatusCancelledByUser", "تم إلغاء العملية بواسطة المستخدم.");
                    OperationsLog.Insert(0, new OperationLogItem
                    {
                        Message = Translator.GetString("StatusCancelledByUser", "تم إلغاء عملية الإصلاح بواسطة المستخدم."),
                        StatusLabel = Translator.GetString("RepairLogCancelled", "إلغاء"),
                        Time = DateTime.Now.ToString("HH:mm:ss"),
                        IsSuccess = false
                    });
                }
                else
                {
                    StatusText = string.Format(Translator.GetString("StatusRepairSuccessFormat", "تم الانتهاء! (نجاح: {0}/{1})"), successCount, InputFiles.Count);
                    if (successCount > 0 && (_settingsService?.Settings.AutoOpenOutputFolder ?? true))
                    {
                        OpenFile(GetOutputDirectoryPath(InputFiles.FirstOrDefault()));
                    }
                }
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
                NotifyPresentationProperties();
            }
        }

        private void BrowseAndSelectFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Multiselect = true,
                Filter = "Audio Files|*.mp3;*.wav;*.m4a;*.flac;*.aac;*.ogg;*.wma|All Files|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                AddFiles(dialog.FileNames);
            }
        }

        private void OpenFile(string path)
        {
            if (!string.IsNullOrEmpty(path) && (File.Exists(path) || Directory.Exists(path)))
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); } catch { }
            }
        }

        private void OpenCurrentOutputFolder()
        {
            string path = OutputFolderPathDisplay;
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                Directory.CreateDirectory(path);
                OpenFile(path);
            }
            catch
            {
                // The processing path reports actual errors; opening the folder is best-effort only.
            }
        }

        private string GetOutputDirectoryPath(string? inputPath)
        {
            string sourceDirectory = !string.IsNullOrWhiteSpace(inputPath)
                ? Path.GetDirectoryName(inputPath) ?? _outputDirectoryPath
                : _outputDirectoryPath;

            return _outputFolderMode switch
            {
                "SourceDir" when !string.IsNullOrWhiteSpace(inputPath) => sourceDirectory,
                "SubDir" when !string.IsNullOrWhiteSpace(inputPath) => Path.Combine(sourceDirectory, "Audio Repair"),
                "Custom" when !string.IsNullOrWhiteSpace(_customOutputFolder) => _customOutputFolder,
                _ => _outputDirectoryPath
            };
        }

        private bool TrySelectCustomOutputFolder()
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = Translator.GetString("CommonChooseFolder", "Choose folder"),
                FolderName = Directory.Exists(_customOutputFolder) ? _customOutputFolder : _outputDirectoryPath
            };

            if (dialog.ShowDialog() != true)
                return false;

            _customOutputFolder = dialog.FolderName;
            Directory.CreateDirectory(_customOutputFolder);
            return true;
        }
    }
}
