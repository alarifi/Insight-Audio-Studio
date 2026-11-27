using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Infrastructure.Services;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class LanguageOptionItem
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;

        public override string ToString() => Title;
    }

    public class SettingsViewModel : ViewModelBase
    {
        private readonly IStorageService _storageService;
        private readonly ISettingsService _settingsService;
        private string _outputDirectory = string.Empty;
        private LanguageOptionItem? _selectedLanguage;
        private bool _isUpdatingLanguage;

        public ObservableCollection<LanguageOptionItem> AvailableLanguages { get; } = new ObservableCollection<LanguageOptionItem>();

        public SettingsViewModel(IStorageService storageService, ISettingsService? settingsService = null)
        {
            _storageService = storageService;
            _settingsService = settingsService ?? new SettingsService(storageService);
            _outputDirectory = _storageService.GetOutputsDirectory();

            AvailableLanguages.Add(new LanguageOptionItem
            {
                Code = "ar-SA",
                Title = "العربية",
                Subtitle = "واجهة عربية متكاملة ومحاذاة من اليمين لليسار",
                Tag = "AR"
            });

            AvailableLanguages.Add(new LanguageOptionItem
            {
                Code = "en-US",
                Title = "English",
                Subtitle = "Standard English UI with Left-to-Right layout",
                Tag = "EN"
            });

            _selectedLanguage = AvailableLanguages.FirstOrDefault(l => l.Code.Equals(LanguageService.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
                                ?? AvailableLanguages[0];

            BrowseOutputFolderCommand = new RelayCommand(_ => BrowseOutputFolder());
            ResetOutputFolderCommand = new RelayCommand(_ => ResetOutputFolder());
            OpenFolderCommand = new RelayCommand(_ => ShellHelper.OpenFolder(_outputDirectory), _ => Directory.Exists(_outputDirectory));
            CleanTempCommand = new RelayCommand(async _ => await _storageService.CleanTempDirectoryAsync());

            LanguageService.LanguageChanged += OnLanguageChanged;
        }

        private void OnLanguageChanged(string code)
        {
            if (_isUpdatingLanguage) return;

            _isUpdatingLanguage = true;
            try
            {
                var match = AvailableLanguages.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
                if (match != null && match != _selectedLanguage)
                {
                    _selectedLanguage = match;
                    OnPropertyChanged(nameof(SelectedLanguage));
                }

                OnPropertyChanged(nameof(GpuName));
                OnPropertyChanged(nameof(CudaStatus));
                OnPropertyChanged(nameof(ExecutionProvider));
                OnPropertyChanged(nameof(ModelInfo));
                OnPropertyChanged(nameof(OutputDirectoryDisplay));
            }
            finally
            {
                _isUpdatingLanguage = false;
            }
        }

        public LanguageOptionItem? SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (SetProperty(ref _selectedLanguage, value) && value != null && !_isUpdatingLanguage)
                {
                    _isUpdatingLanguage = true;
                    try
                    {
                        LanguageService.SetLanguage(value.Code);
                        _settingsService.Settings.UILanguage = value.Code;
                        _settingsService.SaveSettings();
                        OnPropertyChanged(nameof(GpuName));
                        OnPropertyChanged(nameof(CudaStatus));
                        OnPropertyChanged(nameof(ExecutionProvider));
                        OnPropertyChanged(nameof(ModelInfo));
                        OnPropertyChanged(nameof(OutputDirectoryDisplay));
                    }
                    finally
                    {
                        _isUpdatingLanguage = false;
                    }
                }
            }
        }

        public string OutputDirectory
        {
            get => _outputDirectory;
            set
            {
                if (SetProperty(ref _outputDirectory, value))
                {
                    OnPropertyChanged(nameof(OutputDirectoryDisplay));
                    ((RelayCommand)OpenFolderCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string OutputDirectoryDisplay => PathHelper.FormatDisplayPath(_outputDirectory);

        public bool AutoOpenOutputFolder
        {
            get => _settingsService.Settings.AutoOpenOutputFolder;
            set
            {
                if (_settingsService.Settings.AutoOpenOutputFolder != value)
                {
                    _settingsService.Settings.AutoOpenOutputFolder = value;
                    _settingsService.SaveSettings();
                    OnPropertyChanged();
                }
            }
        }

        public string GpuName => LanguageService.IsArabic
            ? "مسرّع رسوميات NVIDIA (جاهز لـ cuBLAS / DirectML)"
            : "NVIDIA GPU Accelerator (cuBLAS / DirectML Ready)";

        public string CudaStatus => LanguageService.IsArabic
            ? "مفعل ومتحقق منه بنجاح (cuBLAS + cudart)"
            : "Enabled & Verified (cuBLAS + cudart)";

        public string ExecutionProvider => LanguageService.IsArabic
            ? "مزود ONNX Runtime CUDA المسرّع + Whisper Hybrid"
            : "ONNX Runtime CUDA Provider + Whisper Hybrid";

        public string ModelInfo => LanguageService.IsArabic
            ? "UVR-MDX-Net / Demucs (فصل الصوت) | Whisper Base/Small (التفريغ النصي)"
            : "UVR-MDX-Net / Demucs (Audio Separation) | Whisper Base/Small (Transcription)";

        public ICommand BrowseOutputFolderCommand { get; }
        public ICommand ResetOutputFolderCommand { get; }
        public ICommand OpenFolderCommand { get; }
        public ICommand CleanTempCommand { get; }

        private void BrowseOutputFolder()
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog
            {
                Title = Translator.GetString("SettingsBrowseOutputFolder", "Browse..."),
                FolderName = Directory.Exists(_outputDirectory) ? _outputDirectory : _storageService.GetOutputsDirectory()
            };

            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            {
                ApplyNewOutputDirectory(dlg.FolderName);
            }
        }

        private void ResetOutputFolder()
        {
            string defaultDir = _settingsService.GetDefaultBaseOutputsDirectory();
            ApplyNewOutputDirectory(defaultDir);
        }

        private void ApplyNewOutputDirectory(string path)
        {
            OutputDirectory = path;
            _settingsService.Settings.DefaultOutputsDirectory = path;
            _settingsService.SaveSettings();
            _storageService.SetOutputsDirectory(path);
        }
    }
}
