using System;
using System.Linq;
using System.Windows.Controls;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class ConverterView : UserControl
    {
        public ConverterView()
        {
            InitializeComponent();
        }

        private void FileDropZone_FilesSelected(object? sender, string[] files)
        {
            if (DataContext is ConverterViewModel vm)
            {
                vm.AddFiles(files);
                FileDropZone.SetFilesDisplay(vm.InputFiles.ToArray());
            }
        }

        private void ClearSelection_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            FileDropZone.Reset();
        }

        private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is ConverterViewModel vm && sender is ComboBox comboBox && comboBox.SelectedValue is string format)
                vm.SelectedFormat = format;
        }

        private void BitrateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is not ConverterViewModel vm || sender is not ComboBox comboBox || comboBox.SelectedItem is not ComboBoxItem item || item.Tag is null)
                return;

            if (int.TryParse(item.Tag.ToString(), out int bitrate))
                vm.SelectedBitrate = bitrate;
        }
    }
}
