using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace AudioStudio.Presentation.Controls
{
    public partial class DropZoneControl : UserControl
    {
        public static readonly DependencyProperty IsCompactProperty =
            DependencyProperty.Register(
                nameof(IsCompact),
                typeof(bool),
                typeof(DropZoneControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty AllowMultipleFilesProperty =
            DependencyProperty.Register(
                nameof(AllowMultipleFiles),
                typeof(bool),
                typeof(DropZoneControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty AccentBrushProperty =
            DependencyProperty.Register(
                nameof(AccentBrush),
                typeof(Brush),
                typeof(DropZoneControl),
                new PropertyMetadata(CreateFrozenBrush("#00F2FE")));

        public static readonly DependencyProperty ActiveAccentBrushProperty =
            DependencyProperty.Register(
                nameof(ActiveAccentBrush),
                typeof(Brush),
                typeof(DropZoneControl),
                new PropertyMetadata(CreateFrozenBrush("#00E676")));

        public event EventHandler<string>? FileSelected;
        public event EventHandler<string[]>? FilesSelected;
        public event EventHandler? FileCleared;

        public DropZoneControl()
        {
            InitializeComponent();
        }

        public bool IsCompact
        {
            get => (bool)GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        public bool AllowMultipleFiles
        {
            get => (bool)GetValue(AllowMultipleFilesProperty);
            set => SetValue(AllowMultipleFilesProperty, value);
        }

        public Brush AccentBrush
        {
            get => (Brush)GetValue(AccentBrushProperty);
            set => SetValue(AccentBrushProperty, value);
        }

        public Brush ActiveAccentBrush
        {
            get => (Brush)GetValue(ActiveAccentBrushProperty);
            set => SetValue(ActiveAccentBrushProperty, value);
        }

        private void UserControl_DragEnter(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.None;
                return;
            }

            e.Effects = DragDropEffects.Copy;
            DropBorder.BorderBrush = ActiveAccentBrush;
            DropBorder.Background = BrushFrom("#20283A");
            DashRect.Stroke = ActiveAccentBrush;
            DashRect.Opacity = 1.0;
            e.Handled = true;
        }

        private void UserControl_DragLeave(object sender, DragEventArgs e)
        {
            ResetVisualState();
        }

        private void UserControl_Drop(object sender, DragEventArgs e)
        {
            ResetVisualState();
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                return;

            var files = ((string[])e.Data.GetData(DataFormats.FileDrop))
                .Where(File.Exists)
                .ToArray();

            if (files.Length == 0)
                return;

            OnFilesChosen(AllowMultipleFiles ? files : new[] { files[0] });
            e.Handled = true;
        }

        private void UserControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;

            Focus();
            ShowFileDialog();
            e.Handled = true;
        }

        private void UserControl_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Space)
                return;

            ShowFileDialog();
            e.Handled = true;
        }

        public void SetFileChosen(string filePath)
        {
            if (File.Exists(filePath))
                OnFilesChosen(new[] { filePath });
        }

        public void SetFilesDisplay(string[] filePaths)
        {
            var validFiles = filePaths.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (validFiles.Length == 0)
            {
                Reset();
                return;
            }

            UpdateSelectionDisplay(validFiles);
        }

        public void Reset()
        {
            TitleText.SetResourceReference(TextBlock.TextProperty, "DropZoneTitle");
            TitleText.ToolTip = null;
            TitleText.ClearValue(FlowDirectionProperty);
            SubText.SetResourceReference(TextBlock.TextProperty, "DropZoneSubtitle");
            SubText.ClearValue(FlowDirectionProperty);
            ClearFileButton.Visibility = Visibility.Collapsed;
            ResetVisualState();
        }

        private void ClearFileButton_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            Reset();
            FileCleared?.Invoke(this, EventArgs.Empty);
        }

        private void ShowFileDialog()
        {
            var dialog = new OpenFileDialog
            {
                Title = Helpers.Translator.GetString("SelectAudioOrVideoFiles", "Select audio or video files"),
                Filter = "Media Files (*.mp3;*.wav;*.flac;*.aac;*.ogg;*.m4a;*.mp4;*.mkv;*.mov)|*.mp3;*.wav;*.flac;*.aac;*.ogg;*.m4a;*.mp4;*.mkv;*.mov|All Files (*.*)|*.*",
                Multiselect = AllowMultipleFiles
            };

            if (dialog.ShowDialog() == true)
                OnFilesChosen(dialog.FileNames);
        }

        private void OnFilesChosen(string[] filePaths)
        {
            var validFiles = filePaths.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (validFiles.Length == 0)
                return;

            UpdateSelectionDisplay(validFiles);
            FilesSelected?.Invoke(this, validFiles);
            FileSelected?.Invoke(this, validFiles[0]);
        }

        private void UpdateSelectionDisplay(string[] validFiles)
        {

            if (validFiles.Length == 1)
            {
                var info = new FileInfo(validFiles[0]);
                TitleText.Text = info.Name;
                TitleText.ToolTip = info.Name;
                TitleText.FlowDirection = FlowDirection.LeftToRight;
                SubText.FlowDirection = FlowDirection.LeftToRight;
                SubText.Text = $"{info.Length / 1024.0 / 1024.0:F2} MB • {info.Extension.TrimStart('.').ToUpperInvariant()}";
            }
            else
            {
                var totalBytes = validFiles.Sum(path => new FileInfo(path).Length);
                string format = Helpers.Translator.GetString("SelectedFilesCountFormat", "{0} files selected");
                TitleText.Text = string.Format(format, validFiles.Length);
                TitleText.ToolTip = string.Join(Environment.NewLine, validFiles.Select(Path.GetFileName));
                TitleText.ClearValue(FlowDirectionProperty);
                SubText.FlowDirection = FlowDirection.LeftToRight;
                string batchText = Helpers.Translator.GetString("BatchFilesLabel", "Batch");
                SubText.Text = $"{totalBytes / 1024.0 / 1024.0:F2} MB • {batchText}";
            }

            ClearFileButton.Visibility = Visibility.Visible;
        }

        private void ResetVisualState()
        {
            DropBorder.BorderBrush = AccentBrush;
            DropBorder.Background = BrushFrom("#1E222D");
            DashRect.Stroke = AccentBrush;
            DashRect.Opacity = 0.6;
        }

        private static SolidColorBrush BrushFrom(string value) =>
            new((Color)ColorConverter.ConvertFromString(value));

        private static SolidColorBrush CreateFrozenBrush(string value)
        {
            var brush = BrushFrom(value);
            brush.Freeze();
            return brush;
        }
    }
}
