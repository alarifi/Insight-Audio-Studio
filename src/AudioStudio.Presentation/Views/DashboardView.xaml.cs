using System.Windows;
using System.Windows.Controls;
using AudioStudio.Core.Enums;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class DashboardView : UserControl
    {
        private DashboardViewModel? _boundViewModel;

        public DashboardView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Loaded += OnDashboardLoaded;
            Unloaded += (_, _) => DetachViewModelEvents();
        }

        private void OnDashboardLoaded(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(App.StartupFilePath) && System.IO.File.Exists(App.StartupFilePath))
            {
                if (DataContext is DashboardViewModel vm)
                {
                    vm.InputFilePath = App.StartupFilePath;
                    WaveVisualizer.LoadAudioFile(App.StartupFilePath);
                    DropZone?.SetFileChosen(App.StartupFilePath);
                }
            }
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            DetachViewModelEvents();

            _boundViewModel = DataContext as DashboardViewModel;
            if (_boundViewModel is null) return;

            if (!string.IsNullOrEmpty(App.StartupFilePath) && System.IO.File.Exists(App.StartupFilePath))
            {
                _boundViewModel.InputFilePath = App.StartupFilePath;
                WaveVisualizer.LoadAudioFile(App.StartupFilePath);
                DropZone?.SetFileChosen(App.StartupFilePath);
            }

            _boundViewModel.ProcessingStarted += OnProcessingStarted;
            _boundViewModel.ProcessingCompleted += OnProcessingCompleted;
        }

        private void DetachViewModelEvents()
        {
            if (_boundViewModel is null) return;

            _boundViewModel.ProcessingStarted -= OnProcessingStarted;
            _boundViewModel.ProcessingCompleted -= OnProcessingCompleted;
            _boundViewModel = null;
        }

        private void OnProcessingStarted(object? sender, System.EventArgs e) =>
            WaveVisualizer.StartAnimation();

        private void OnProcessingCompleted(object? sender, System.EventArgs e) =>
            WaveVisualizer.StopAnimation();

        private void DropZoneControl_FileSelected(object? sender, string filePath)
        {
            if (DataContext is DashboardViewModel vm)
            {
                vm.InputFilePath = filePath;
                WaveVisualizer.LoadAudioFile(filePath);
            }
        }

        private void DropZoneControl_FileCleared(object? sender, System.EventArgs e)
        {
            if (DataContext is DashboardViewModel vm)
            {
                vm.InputFilePath = string.Empty;
                WaveVisualizer.StartAnimation();
            }
        }

        private void ModelCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is DashboardViewModel vm && sender is ComboBox cb)
            {
                vm.SelectedAIModel = cb.SelectedIndex switch
                {
                    0 => AIModelType.WhisperBase,
                    1 => AIModelType.WhisperMedium,
                    2 => AIModelType.WhisperLarge,
                    _ => AIModelType.WhisperBase
                };
            }
        }

        private void LangCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is DashboardViewModel vm && sender is ComboBox cb)
            {
                vm.SelectedLanguage = cb.SelectedIndex switch
                {
                    0 => AudioStudio.Core.Enums.Language.Auto,
                    1 => AudioStudio.Core.Enums.Language.Arabic,
                    2 => AudioStudio.Core.Enums.Language.English,
                    3 => AudioStudio.Core.Enums.Language.Spanish,
                    4 => AudioStudio.Core.Enums.Language.French,
                    5 => AudioStudio.Core.Enums.Language.German,
                    6 => AudioStudio.Core.Enums.Language.Italian,
                    7 => AudioStudio.Core.Enums.Language.Portuguese,
                    8 => AudioStudio.Core.Enums.Language.Russian,
                    9 => AudioStudio.Core.Enums.Language.Turkish,
                    10 => AudioStudio.Core.Enums.Language.Dutch,
                    11 => AudioStudio.Core.Enums.Language.Polish,
                    12 => AudioStudio.Core.Enums.Language.Chinese,
                    13 => AudioStudio.Core.Enums.Language.Japanese,
                    14 => AudioStudio.Core.Enums.Language.Korean,
                    15 => AudioStudio.Core.Enums.Language.Hindi,
                    _ => AudioStudio.Core.Enums.Language.Auto
                };
            }
        }

        private void OutputTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is DashboardViewModel vm && sender is ComboBox cb)
            {
                vm.SelectedOutputType = cb.SelectedIndex switch
                {
                    0 => ProcessingOutputType.SubtitlesOnly,
                    1 => ProcessingOutputType.VocalsOnly,
                    2 => ProcessingOutputType.MusicOnly,
                    3 => ProcessingOutputType.VocalsAndSubtitles,
                    4 => ProcessingOutputType.AllOutputs,
                    _ => ProcessingOutputType.VocalsAndSubtitles
                };
            }
        }
        private void ProcessingDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is DashboardViewModel vm && sender is ComboBox cb)
            {
                vm.SelectedProcessingDevice = cb.SelectedIndex switch
                {
                    0 => ProcessingDevice.Auto,
                    1 => ProcessingDevice.Cpu,
                    2 => ProcessingDevice.NvidiaGpu,
                    _ => ProcessingDevice.Auto
                };
            }
        }

    }
}
