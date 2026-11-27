using System.Windows;

using AudioStudio.Infrastructure.Services;

using AudioStudio.Presentation.Services;

using AudioStudio.Presentation.ViewModels;



namespace AudioStudio.Presentation

{

    public partial class MainWindow : Window

    {

        public MainWindow()

        {

            InitializeComponent();

            

            var storageService = new FileStorageService();

            var settingsService = new SettingsService(storageService);

            if (!string.IsNullOrWhiteSpace(settingsService.Settings.DefaultOutputsDirectory))

            {

                storageService.SetOutputsDirectory(settingsService.Settings.DefaultOutputsDirectory);

            }

            if (!string.IsNullOrWhiteSpace(settingsService.Settings.UILanguage))

            {

                LanguageService.SetLanguage(settingsService.Settings.UILanguage);

            }

            var audioProcessor = new FfmpegService(storageService);

            var vocalSeparator = new OnnxVocalSeparatorService(storageService, audioProcessor);

            var transService = new TranscriptionService(storageService);

            var licenseService = new LicenseActivationService(storageService);

            var enhancementService = new AudioEnhancementService(storageService);

            var effectsService = new AudioEffectsService(storageService);

            var previewService = new AudioPreviewService(storageService);

            var coverArtService = new CoverArtService(storageService);

            var coverMetadataService = new CoverMetadataService(storageService, audioProcessor);

            var imageProcessorService = new ImageProcessorService();



            DataContext = new MainViewModel(audioProcessor, vocalSeparator, transService, storageService, licenseService, enhancementService, effectsService, previewService, coverMetadataService, coverArtService, imageProcessorService, settingsService);

        }



        private void LanguageButton_Click(object sender, RoutedEventArgs e)

        {

            if (sender is FrameworkElement element && element.ContextMenu != null)

            {

                element.ContextMenu.PlacementTarget = element;

                element.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;

                element.ContextMenu.IsOpen = true;

            }

        }

        private void Minimize_Click(object sender, RoutedEventArgs e)

        {

            WindowState = WindowState.Minimized;

        }



        private void Maximize_Click(object sender, RoutedEventArgs e)

        {

            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        }



        private void Close_Click(object sender, RoutedEventArgs e)

        {

            Close();

        }

    }

}

