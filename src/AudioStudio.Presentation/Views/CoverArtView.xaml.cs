using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class CoverArtView : UserControl
    {
        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tiff", ".gif"
        };

        public CoverArtView()
        {
            InitializeComponent();
        }

        private void CoverDropZone_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
                var file = files.FirstOrDefault(f => AllowedImageExtensions.Contains(Path.GetExtension(f)));

                if (file != null && DataContext is CoverArtViewModel vm)
                {
                    vm.LoadCoverImage(file);
                }
            }
        }

        private void CoverDropZone_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DataContext is CoverArtViewModel vm && vm.BrowseImageCommand.CanExecute(null))
            {
                vm.BrowseImageCommand.Execute(null);
            }
        }

        private void FileDropZone_FilesSelected(object sender, string[] files)
        {
            if (DataContext is CoverArtViewModel vm)
            {
                vm.AddFiles(files);
            }
        }
    }
}
