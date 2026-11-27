using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class ConverterViewModel : ViewModelBase
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private string _selectedFormat = "MP3";
        private int _selectedBitrate = 192;
        private bool _isConverting = false;
        private string _statusText = LanguageService.IsArabic ? "جاهز" : "Ready";
        
        // Output Folder Mode: 0=Default, 1=SameSource, 2=Subfolder, 3=Custom
        private int _outputFolderMode = 0;
        private string _customOutputFolder = string.Empty;

        // UI Presentation-Only Properties
        private bool _preserveQuality = true;
        private bool _removeSilence = true;
        private bool _normalizeAudio = true;
        private bool _autoOptimizeVolume = true;

        private bool _extractCoverArtFromVideo = false;
        private string _coverArtTimestamp = "00:00:00";

        public ObservableCollection<string> InputFiles { get; } = new ObservableCollection<string>();
        public ObservableCollection<OperationLogItem> OperationsLog { get; } = new ObservableCollection<OperationLogItem>();

        public ConverterViewModel(IAudioProcessorService audioProcessor, IStorageService storageService, ISettingsService? settingsService = null)
        {
            _audioProcessor = audioProcessor;
            _storageService = storageService;
            _settingsService = settingsService;

            ConvertCommand = new RelayCommand(async _ => await ConvertAsync(), _ => !IsConverting && InputFiles.Count > 0);
            OpenOutputCommand = new RelayCommand(_ => OpenFile(OutputDirectoryPath), _ => Directory.Exists(OutputDirectoryPath));
            BrowseCommand = new RelayCommand(_ => BrowseAndSelectFile());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelection(), _ => InputFiles.Count > 0);
            ClearLogCommand = new RelayCommand(_ => OperationsLog.Clear());

            OperationsLog.Add(new OperationLogItem
            {
                Message = Translator.GetString("LogConverterInit", LanguageService.IsArabic ? "تم تهيئة محرك تحويل وضغط الصوت الفائق جاهز للعمل" : "Advanced audio converter engine initialized and ready."),
                Time = DateTime.Now.ToString("HH:mm:ss"),
                IsSuccess = true
            });

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsConverting)
                {
                    StatusText = Translator.GetString("EngineReady", LanguageService.IsArabic ? "جاهز" : "Ready");
                }
                OnPropertyChanged(nameof(DropZoneText));
                OnPropertyChanged(nameof(SelectedFileName));
                OnPropertyChanged(nameof(SelectedFileFormat));
            };
        }

        public void AddFiles(string[] files)
        {
            foreach (var f in files)
            {
                if (File.Exists(f) && !InputFiles.Contains(f))
                    InputFiles.Add(f);
            }
            NotifyPresentationProperties();
        }

        private void ClearSelection()
        {
            InputFiles.Clear();
            StatusText = Translator.GetString("EngineReady", "Ready");
            NotifyPresentationProperties();
        }

        private void NotifyPresentationProperties()
        {
            ((RelayCommand)ConvertCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ClearSelectionCommand).RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFileName));
            OnPropertyChanged(nameof(SelectedFileFormat));
            OnPropertyChanged(nameof(SelectedFileSize));
            OnPropertyChanged(nameof(EstimatedSizeAfterText));
            OnPropertyChanged(nameof(EstimatedSavingsText));
            OnPropertyChanged(nameof(DropZoneText));
            OnPropertyChanged(nameof(OutputDirectoryPath)); // Update path when files change (for SameSource mode)
        }

        public string SelectedFormat
        {
            get => _selectedFormat;
            set => SetProperty(ref _selectedFormat, value);
        }

        public int SelectedBitrate
        {
            get => _selectedBitrate;
            set
            {
                if (SetProperty(ref _selectedBitrate, value))
                {
                    OnPropertyChanged(nameof(EstimatedSizeAfterText));
                    OnPropertyChanged(nameof(EstimatedSavingsText));
                }
            }
        }

        public bool IsConverting
        {
            get => _isConverting;
            set { if (SetProperty(ref _isConverting, value)) ((RelayCommand)ConvertCommand).RaiseCanExecuteChanged(); }
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public int OutputFolderMode
        {
            get => _outputFolderMode;
            set
            {
                if (SetProperty(ref _outputFolderMode, value))
                {
                    if (value == 3) // Custom Folder selected
                    {
                        BrowseForOutputFolder();
                    }
                    OnPropertyChanged(nameof(OutputDirectoryPath));
                }
            }
        }

        public string OutputDirectoryPathFormatted => PathHelper.FormatDisplayPath(OutputDirectoryPath);
        public string OutputDirectoryPath {
            get
            {
                if (OutputFolderMode == 3 && !string.IsNullOrEmpty(_customOutputFolder))
                {
                    return _customOutputFolder;
                }

                if (HasSelectedFile)
                {
                    string firstFileDir = Path.GetDirectoryName(InputFiles[0]) ?? string.Empty;
                    
                    if (OutputFolderMode == 1 && !string.IsNullOrEmpty(firstFileDir)) // Same Source
                    {
                        return firstFileDir;
                    }
                    if (OutputFolderMode == 2 && !string.IsNullOrEmpty(firstFileDir)) // Subfolder
                    {
                        return Path.Combine(firstFileDir, "Converted");
                    }
                }

                // Default
                return _storageService.GetTaskOutputDirectory("Audio Converter");
            }
        }

        private void BrowseForOutputFolder()
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog
            {
                Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString()
                    ?? "Choose folder"
            };

            if (dlg.ShowDialog() == true)
            {
                _customOutputFolder = dlg.FolderName;
            }
            else
            {
                // Revert to Default if cancelled and no custom folder was selected before
                if (string.IsNullOrEmpty(_customOutputFolder))
                {
                    OutputFolderMode = 0; 
                }
            }
            OnPropertyChanged(nameof(OutputDirectoryPath));
        }

        // UI Presentation Helpers
        public bool HasSelectedFile => InputFiles.Count > 0;
        
        public string DropZoneText => HasSelectedFile 
            ? (InputFiles.Count == 1 ? Path.GetFileName(InputFiles[0]) : string.Format(Translator.GetString("SelectedFilesReadyFormat", "{0} files selected & ready"), InputFiles.Count)) 
            : Translator.GetString("ConverterDropTitle", "اسحب ملفات الصوت هنا");

        public string SelectedFileName => HasSelectedFile 
            ? (InputFiles.Count == 1 ? Path.GetFileName(InputFiles[0]) : string.Format(Translator.GetString("SelectedFilesCountFormat", "{0} files selected"), InputFiles.Count)) 
            : string.Empty;
        
        public string SelectedFileFormat => HasSelectedFile 
            ? (InputFiles.Count == 1 ? Path.GetExtension(InputFiles[0]).ToUpperInvariant().TrimStart('.') : Translator.GetString("MultiBatch", "Batch")) 
            : string.Empty;
        
        public string SelectedFileSize 
        {
            get 
            {
                if (!HasSelectedFile) return "0 MB";
                double totalBytes = InputFiles.Sum(f => new FileInfo(f).Length);
                return $"{totalBytes / 1024.0 / 1024.0:F1} MB";
            }
        }

        public string EstimatedSizeAfterText
        {
            get
            {
                if (!HasSelectedFile) return "0 MB";
                double totalMb = InputFiles.Sum(f => new FileInfo(f).Length) / 1024.0 / 1024.0;
                double ratio = SelectedBitrate / 1411.0;
                double estMb = Math.Max(0.5, totalMb * ratio);
                return $"~ {estMb:F1} MB";
            }
        }

        public string EstimatedSavingsText
        {
            get
            {
                if (!HasSelectedFile) return "0%";
                int savings = (int)(100 - (SelectedBitrate / 1411.0 * 100));
                savings = Math.Max(10, Math.Min(92, savings));
                return $"🔻 {savings}%";
            }
        }

        // Smart Compression Checkboxes
        public bool PreserveQuality { get => _preserveQuality; set => SetProperty(ref _preserveQuality, value); }
        public bool RemoveSilence { get => _removeSilence; set => SetProperty(ref _removeSilence, value); }
        public bool NormalizeAudio { get => _normalizeAudio; set => SetProperty(ref _normalizeAudio, value); }
        public bool AutoOptimizeVolume { get => _autoOptimizeVolume; set => SetProperty(ref _autoOptimizeVolume, value); }

        public bool ExtractCoverArtFromVideo { get => _extractCoverArtFromVideo; set => SetProperty(ref _extractCoverArtFromVideo, value); }
        public string CoverArtTimestamp { get => _coverArtTimestamp; set => SetProperty(ref _coverArtTimestamp, value); }

        public ICommand ConvertCommand { get; }
        public ICommand OpenOutputCommand { get; }
        public ICommand BrowseCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand ClearLogCommand { get; }

        private void BrowseAndSelectFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Translator.GetString("SelectAudioOrVideoFiles", "اختر ملفات الصوت أو الفيديو"),
                Filter = "Media Files (*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov)|*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov|All Files (*.*)|*.*",
                Multiselect = true
            };

            if (dlg.ShowDialog() == true)
            {
                AddFiles(dlg.FileNames);
            }
        }

        private async Task ConvertAsync()
        {
            if (InputFiles.Count == 0) return;

            IsConverting = true;
            
            try
            {
                string outDir = OutputDirectoryPath;
                if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

                foreach (var file in InputFiles.ToList())
                {
                    string baseName = Path.GetFileNameWithoutExtension(file);
                    string ext = SelectedFormat.ToLowerInvariant();
                    StatusText = string.Format(Translator.GetString("ConvertingAndCompressing", "جارٍ تحويل وضغط: {0}..."), baseName);

                    string outPath = Path.Combine(outDir, $"{baseName}_converted.{ext}");
                    int counter = 1;
                    while (File.Exists(outPath))
                    {
                        outPath = Path.Combine(outDir, $"{baseName}_converted_{counter}.{ext}");
                        counter++;
                    }

                    await _audioProcessor.ConvertAudioAsync(file, outPath, ext, SelectedBitrate, 44100);

                    // Step: Embed Cover Art if enabled and input is a video
                    if (ExtractCoverArtFromVideo)
                    {
                        string inExt = Path.GetExtension(file).ToLowerInvariant();
                        if (inExt == ".mp4" || inExt == ".mkv" || inExt == ".mov" || inExt == ".avi")
                        {
                            StatusText = string.Format(Translator.GetString("ExtractingCoverFromVideo", "استخراج الغلاف من الفيديو: {0}..."), baseName);
                            try
                            {
                                await _audioProcessor.EmbedVideoFrameAsCoverAsync(file, outPath, CoverArtTimestamp, default);
                            }
                            catch (Exception ex)
                            {
                                OperationsLog.Insert(0, new OperationLogItem
                                {
                                    Message = string.Format(Translator.GetString("ConversionWarningCover", "تحذير: فشل استخراج الغلاف ({0})"), ex.Message),
                                    Time = DateTime.Now.ToString("HH:mm:ss"),
                                    IsSuccess = false
                                });
                            }
                        }
                    }

                    OperationsLog.Insert(0, new OperationLogItem
                    {
                        Message = string.Format(Translator.GetString("ConversionSuccessFile", "تم تحويل {0} إلى {1} بنجاح ({2} kbps)"), baseName, ext, SelectedBitrate),
                        Time = DateTime.Now.ToString("HH:mm:ss"),
                        IsSuccess = true
                    });
                }
                StatusText = Translator.GetString("ConvertSuccess", "🎉 تم تنفيذ التحويل والضغط بنجاح فائق!");
                
                if (_settingsService?.Settings.AutoOpenOutputFolder ?? true)
                {
                    OpenFile(outDir);
                }
                // Refresh path in case it changed
                OnPropertyChanged(nameof(OutputDirectoryPath));
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("ConvertFailed", "❌ فشل التحويل: ") + ex.Message;
                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message = $"{Translator.GetString("ConvertFailed", "❌ فشل التحويل: ")}{ex.Message}",
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    IsSuccess = false
                });
                MessageBox.Show(ex.Message, Translator.GetString("ConverterErrorTitle", "خطأ في المحول"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsConverting = false;
            }
        }

        private void OpenFile(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Process.Start("explorer.exe", path);
                }
            }
            catch { }
        }
    }

    public class OperationLogItem
    {
        public string FileName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public string StatusLabel { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public bool IsSuccess { get; set; } = true;
    }
}
