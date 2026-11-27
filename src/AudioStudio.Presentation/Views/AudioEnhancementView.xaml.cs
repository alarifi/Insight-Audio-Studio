using System;
using System.Windows;
using System.Windows.Controls;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class AudioEnhancementView : UserControl
    {
        public AudioEnhancementView()
        {
            InitializeComponent();
        }

        private void FileDropZone_FilesSelected(object sender, string[] files)
        {
            if (DataContext is AudioEnhancementViewModel vm)
            {
                vm.LoadFiles(files);
            }
        }

        private void FileDropZone_FileCleared(object? sender, EventArgs e)
        {
            if (DataContext is AudioEnhancementViewModel vm)
            {
                vm.ClearSelectionCommand.Execute(null);
            }
        }

        private void PlayPreview_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not AudioEnhancementViewModel vm)
                return;

            var path = GetPreviewPath(vm);
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                PreviewPlayer.Stop();
                PreviewPlayer.Source = new Uri(path, UriKind.Absolute);
                PreviewPlayer.Position = TimeSpan.Zero;
                PreviewPlayer.Play();
            }
            catch
            {
            }
        }

        private void PausePreview_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PreviewPlayer.Pause();
            }
            catch
            {
            }
        }

        private void StopPreview_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PreviewPlayer.Stop();
                PreviewPlayer.Position = TimeSpan.Zero;
            }
            catch
            {
            }
        }

        private static string? GetPreviewPath(AudioEnhancementViewModel vm)
        {
            if (!string.IsNullOrWhiteSpace(vm.FinalOutputPathDisplay) && System.IO.File.Exists(vm.FinalOutputPathDisplay))
            {
                return vm.FinalOutputPathDisplay;
            }

            return vm.SelectedFilePath;
        }
    }
}
