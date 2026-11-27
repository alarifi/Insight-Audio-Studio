using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class AudioMergerView : UserControl
    {
        public AudioMergerView()
        {
            InitializeComponent();
        }

        private async void MergerDropZone_FilesSelected(object? sender, string[] files)
        {
            if (DataContext is AudioMergerViewModel vm)
                await vm.AddFilesAsync(files);
        }

        private void ClearSelection_Click(object sender, RoutedEventArgs e)
        {
            MergerDropZone.Reset();
        }

        private void DropZone_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) && sender is Border border)
            {
                border.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00F2FE"));
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C2836"));
            }
        }

        private void DropZone_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0078FF"));
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#121620"));
            }
        }

        private async void DropZone_Drop(object sender, DragEventArgs e)
        {
            DropZone_DragLeave(sender, e);
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    if (DataContext is AudioMergerViewModel vm)
                    {
                        await vm.AddFilesAsync(files);
                    }
                }
            }
        }
        
        private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is AudioMergerViewModel vm && sender is ComboBox comboBox && comboBox.SelectedValue is string format)
                vm.SelectedFormat = format;
        }

        private void BitrateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is AudioMergerViewModel vm && sender is ComboBox cb && cb.SelectedItem is ComboBoxItem item && item.Tag != null)
            {
                if (int.TryParse(item.Tag.ToString(), out int bitrate))
                {
                    vm.SelectedBitrate = bitrate;
                }
            }
        }
    }
}
