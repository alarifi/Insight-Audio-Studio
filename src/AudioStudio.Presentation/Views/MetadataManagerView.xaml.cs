using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class MetadataManagerView : UserControl
    {
        public MetadataManagerView()
        {
            InitializeComponent();
        }

        private void UserControl_Drop(object sender, DragEventArgs e)
        {
            if (DataContext is not MetadataManagerViewModel vm || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return;

            var files = ((string[])e.Data.GetData(DataFormats.FileDrop)!).Where(File.Exists).ToArray();
            if (files.Length == 0)
                return;

            _ = vm.LoadFilesAsync(files);
        }
    }
}
