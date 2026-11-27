using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private object? _currentView;

        public HomeDashboardViewModel HomeVM { get; }
        public DashboardViewModel DashboardVM { get; }
        public ConverterViewModel ConverterVM { get; }
        public AudioTrimmerViewModel TrimmerVM { get; }
        public AudioMergerViewModel MergerVM { get; }
        public SettingsViewModel SettingsVM { get; }
        public AboutViewModel AboutVM { get; }
        public AudioEnhancementViewModel EnhancementVM { get; }
        public AudioEffectsViewModel SpatialAudioVM { get; }
        public CoverArtViewModel CoverArtVM { get; }
        public MetadataManagerViewModel MetadataVM { get; }
        public AudioRepairViewModel AudioRepairVM { get; }

        public MainViewModel(
            IAudioProcessorService audioProcessor,
            IVocalSeparatorService vocalSeparator,
            ITranscriptionService transcriptionService,
            IStorageService storageService,
            ILicenseService licenseService,
            IAudioEnhancementService enhancementService,
            IAudioEffectsService effectsService,
            IAudioPreviewService previewService,
            CoverMetadataService coverMetadataService,
            CoverArtService coverArtService,
            ImageProcessorService imageProcessorService,
            ISettingsService? settingsService = null)
        {
            DashboardVM = new DashboardViewModel(audioProcessor, vocalSeparator, transcriptionService, storageService, settingsService);
            ConverterVM = new ConverterViewModel(audioProcessor, storageService, settingsService);
            TrimmerVM = new AudioTrimmerViewModel(audioProcessor, storageService, settingsService);
            MergerVM = new AudioMergerViewModel(audioProcessor, storageService, settingsService);
            SettingsVM = new SettingsViewModel(storageService, settingsService);
            AboutVM = new AboutViewModel(licenseService);
            EnhancementVM = new AudioEnhancementViewModel(enhancementService, previewService, storageService, audioProcessor, settingsService);
            SpatialAudioVM = new AudioEffectsViewModel(effectsService, previewService, storageService, audioProcessor, settingsService);
            CoverArtVM = new CoverArtViewModel(coverArtService, coverMetadataService, imageProcessorService, storageService, settingsService);
            MetadataVM = new MetadataManagerViewModel(new MetadataTagService(audioProcessor, coverMetadataService), new MetadataRecognitionService(storageService), coverArtService, coverMetadataService, imageProcessorService, audioProcessor, previewService, storageService, settingsService);
            AudioRepairVM = new AudioRepairViewModel(audioProcessor, storageService, settingsService);
            HomeVM = new HomeDashboardViewModel(this);

            CurrentView = HomeVM;

            NavigateCommand = new RelayCommand(param =>
            {
                if (param is string tab)
                {
                    switch (tab)
                    {
                        case "Home":
                            CurrentView = HomeVM;
                            break;
                        case "Dashboard":
                            CurrentView = DashboardVM;
                            break;
                        case "AudioRepair":
                            CurrentView = AudioRepairVM;
                            break;
                        case "Converter":
                            CurrentView = ConverterVM;
                            break;
                        case "Settings":
                            CurrentView = SettingsVM;
                            break;
                        case "About":
                            CurrentView = AboutVM;
                            break;
                        case "SpatialAudio":
                            CurrentView = SpatialAudioVM;
                            break;
                        case "Enhancement":
                            CurrentView = EnhancementVM;
                            break;
                        case "Trim":
                            CurrentView = TrimmerVM;
                            break;
                        case "Merge":
                            CurrentView = MergerVM;
                            break;
                        case "CoverArt":
                            CurrentView = CoverArtVM;
                            break;
                        case "Metadata":
                            CurrentView = MetadataVM;
                            break;
                        default:
                            CurrentView = HomeVM;
                            break;
                    }
                }
            });

            ToggleLanguageCommand = new RelayCommand(_ => ToggleLanguage());

            Services.LanguageService.LanguageChanged += _ =>
            {
                OnPropertyChanged(nameof(SelectedLanguage));
            };
        }

        public ObservableCollection<LanguageOptionItem> AvailableLanguages => SettingsVM.AvailableLanguages;

        public LanguageOptionItem? SelectedLanguage
        {
            get => SettingsVM.SelectedLanguage;
            set
            {
                SettingsVM.SelectedLanguage = value;
                OnPropertyChanged(nameof(SelectedLanguage));
            }
        }

        public object? CurrentView
        {
            get => _currentView;
            set => SetProperty(ref _currentView, value);
        }

        public ICommand NavigateCommand { get; }
        public ICommand ToggleLanguageCommand { get; }

        private void ToggleLanguage()
        {
            var nextLang = Services.LanguageService.IsArabic ? "en-US" : "ar-SA";
            Services.LanguageService.SetLanguage(nextLang);
        }
    }
}
