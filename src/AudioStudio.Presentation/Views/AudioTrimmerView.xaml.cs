using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class AudioTrimmerView : UserControl
    {
        private readonly DispatcherTimer _playbackTimer;
        private TimeSpan _pendingPlaybackPosition = TimeSpan.Zero;
        private bool _isSeeking;

        public AudioTrimmerView()
        {
            InitializeComponent();
            _playbackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _playbackTimer.Tick += PlaybackTimer_Tick;
            DataContextChanged += AudioTrimmerView_DataContextChanged;
            Unloaded += AudioTrimmerView_Unloaded;
        }

        private void AudioTrimmerView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is INotifyPropertyChanged oldVm)
                oldVm.PropertyChanged -= ViewModel_PropertyChanged;
            if (e.NewValue is INotifyPropertyChanged newVm)
                newVm.PropertyChanged += ViewModel_PropertyChanged;
            Dispatcher.BeginInvoke(new Action(SyncWaveformFromViewModel), DispatcherPriority.Loaded);
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is "StartTime" or "EndTime" or "TotalDuration")
                Dispatcher.BeginInvoke(new Action(SyncWaveformFromViewModel), DispatcherPriority.DataBind);
        }

        private async void TrimmerDropZone_FileSelected(object? sender, string filePath)
        {
            StopPreview(resetPosition: true);
            if (DataContext is AudioTrimmerViewModel vm)
                await vm.LoadFileAsync(filePath);
        }

        private void PlayPreview_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not AudioTrimmerViewModel vm || !vm.HasSelectedFile)
                return;

            var sourceUri = new Uri(vm.InputFilePath, UriKind.Absolute);
            if (PreviewPlayer.Source == null || !string.Equals(PreviewPlayer.Source.LocalPath, sourceUri.LocalPath, StringComparison.OrdinalIgnoreCase))
            {
                _pendingPlaybackPosition = vm.PlaybackPosition;
                PreviewPlayer.Source = sourceUri;
                return;
            }

            PreviewPlayer.Position = vm.PlaybackPosition;
            PreviewPlayer.Play();
            _playbackTimer.Start();
        }

        private void PausePreview_Click(object sender, RoutedEventArgs e)
        {
            PreviewPlayer.Pause();
            _playbackTimer.Stop();
        }

        private void StopPreview_Click(object sender, RoutedEventArgs e)
        {
            StopPreview(resetPosition: true);
        }

        private void SeekSlider_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isSeeking = true;
            SeekSlider.CaptureMouse();
            UpdateSeekSliderFromPoint(e.GetPosition(SeekSlider));
            e.Handled = true;
        }

        private void SeekSlider_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isSeeking || e.LeftButton != MouseButtonState.Pressed)
                return;

            UpdateSeekSliderFromPoint(e.GetPosition(SeekSlider));
            e.Handled = true;
        }

        private void SeekSlider_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is AudioTrimmerViewModel vm && SeekSlider.Maximum > 0)
            {
                UpdateSeekSliderFromPoint(e.GetPosition(SeekSlider));
                var position = TimeSpan.FromSeconds(Math.Clamp(SeekSlider.Value, 0, SeekSlider.Maximum));
                if (PreviewPlayer.Source != null)
                    PreviewPlayer.Position = position;
                vm.SeekTo(position);
            }
            _isSeeking = false;
            SeekSlider.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void UpdateSeekSliderFromPoint(Point point)
        {
            if (SeekSlider.Maximum <= 0 || SeekSlider.ActualWidth <= 0)
                return;

            double ratio = Math.Clamp(point.X / SeekSlider.ActualWidth, 0, 1);
            double seconds = ratio * SeekSlider.Maximum;
            SeekSlider.Value = seconds;

            if (DataContext is AudioTrimmerViewModel vm)
                vm.SeekTo(TimeSpan.FromSeconds(seconds));
        }

        private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (DataContext is not AudioTrimmerViewModel vm || SeekSlider.Maximum <= 0)
                return;

            // Keep keyboard seeking functional as well as mouse dragging.
            // Ignore timer-driven changes unless the slider currently owns focus.
            if (!_isSeeking && !SeekSlider.IsKeyboardFocusWithin)
                return;

            var position = TimeSpan.FromSeconds(Math.Clamp(e.NewValue, 0, SeekSlider.Maximum));
            vm.SeekTo(position);
            if (PreviewPlayer.Source != null)
                PreviewPlayer.Position = position;
        }

        private void PreviewPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            PreviewPlayer.Position = _pendingPlaybackPosition;
            PreviewPlayer.Play();
            _playbackTimer.Start();
        }

        private void PreviewPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            _playbackTimer.Stop();
            if (DataContext is AudioTrimmerViewModel vm)
                vm.UpdatePlaybackPosition(vm.TotalDuration);
        }

        private void PreviewPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            _playbackTimer.Stop();
            if (DataContext is AudioTrimmerViewModel vm)
            {
                string detail = e.ErrorException?.Message ?? "Unknown media error";
                vm.StatusText = $"تعذر تشغيل المعاينة: {detail}";
            }
        }

        private void PlaybackTimer_Tick(object? sender, EventArgs e)
        {
            if (!_isSeeking && DataContext is AudioTrimmerViewModel vm)
                vm.UpdatePlaybackPosition(PreviewPlayer.Position);
        }

        private void Timecode_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not TextBox textBox || !textBox.IsKeyboardFocusWithin ||
                DataContext is not AudioTrimmerViewModel vm ||
                !TimecodeFormatter.TryParse(textBox.Text, out _))
                return;

            if (ReferenceEquals(textBox, StartTimeTextBox))
                vm.CommitStartTimeText(textBox.Text);
            else if (ReferenceEquals(textBox, EndTimeTextBox))
                vm.CommitEndTimeText(textBox.Text);

            SyncWaveformFromViewModel();
        }

        private void StopPreview(bool resetPosition)
        {
            _playbackTimer.Stop();
            PreviewPlayer.Stop();
            if (resetPosition && DataContext is AudioTrimmerViewModel vm)
                vm.UpdatePlaybackPosition(TimeSpan.Zero);
        }

        private void AudioTrimmerView_Unloaded(object sender, RoutedEventArgs e)
        {
            StopPreview(resetPosition: false);
        }

        private void DropZone_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) && sender is Border border)
            {
                border.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF7A00"));
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2A1E15"));
            }
        }

        private void DropZone_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#242B3E"));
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
                    if (DataContext is AudioTrimmerViewModel vm)
                    {
                        await vm.LoadFileAsync(files[0]);
                    }
                }
            }
        }

        private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is AudioTrimmerViewModel vm && sender is ComboBox cb && cb.SelectedItem is ComboBoxItem item)
            {
                vm.SelectedFormat = item.Content?.ToString() ?? "Source";
            }
        }

        private void BitrateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is AudioTrimmerViewModel vm && sender is ComboBox cb && cb.SelectedItem is ComboBoxItem item && item.Tag != null)
            {
                if (int.TryParse(item.Tag.ToString(), out int bitrate))
                {
                    vm.SelectedBitrate = bitrate;
                }
            }
        }

        private void Timecode_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox textBox)
                return;

            e.Handled = true;
            if (string.IsNullOrEmpty(e.Text))
                return;

            foreach (char character in e.Text)
            {
                if (!char.IsDigit(character))
                    return;
            }

            string current = EnsureTimecodeMask(textBox.Text);
            char[] candidate = current.ToCharArray();
            int selectionStart = Math.Clamp(textBox.SelectionStart, 0, candidate.Length);
            int selectionEnd = Math.Clamp(selectionStart + textBox.SelectionLength, selectionStart, candidate.Length);

            for (int index = selectionStart; index < selectionEnd; index++)
            {
                if (char.IsDigit(candidate[index]))
                    candidate[index] = '0';
            }

            int caret = FindEditablePosition(candidate, selectionStart, forward: true);
            foreach (char character in e.Text)
            {
                if (caret < 0)
                    break;
                candidate[caret] = character;
                caret = FindEditablePosition(candidate, caret + 1, forward: true);
            }

            string value = new string(candidate);
            if (!TimecodeFormatter.TryParse(value, out _))
                return;

            textBox.Text = value;
            textBox.CaretIndex = caret >= 0 ? caret : value.Length;
        }

        private void Timecode_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not TextBox textBox)
                return;

            if (e.Key == Key.Enter)
            {
                CommitTimecode(textBox);
                textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Escape)
            {
                RestoreTimecode(textBox);
                e.Handled = true;
                return;
            }

            if (e.Key != Key.Back && e.Key != Key.Delete)
                return;

            char[] candidate = EnsureTimecodeMask(textBox.Text).ToCharArray();
            int selectionStart = Math.Clamp(textBox.SelectionStart, 0, candidate.Length);
            int selectionEnd = Math.Clamp(selectionStart + textBox.SelectionLength, selectionStart, candidate.Length);
            int caret = selectionStart;

            if (selectionEnd > selectionStart)
            {
                for (int index = selectionStart; index < selectionEnd; index++)
                {
                    if (char.IsDigit(candidate[index]))
                        candidate[index] = '0';
                }
            }
            else
            {
                int index = e.Key == Key.Back
                    ? FindEditablePosition(candidate, selectionStart - 1, forward: false)
                    : FindEditablePosition(candidate, selectionStart, forward: true);
                if (index >= 0)
                {
                    candidate[index] = '0';
                    caret = index;
                }
            }

            textBox.Text = new string(candidate);
            textBox.CaretIndex = Math.Clamp(caret, 0, candidate.Length);
            e.Handled = true;
        }

        private void Timecode_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox textBox ||
                !e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true))
            {
                e.CancelCommand();
                return;
            }

            string pasted = e.SourceDataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
            pasted = pasted.Trim();
            if (!TimecodeFormatter.TryParse(pasted, out _))
            {
                e.CancelCommand();
                return;
            }

            textBox.Text = pasted;
            textBox.CaretIndex = pasted.Length;
            e.CancelCommand();
        }

        private void Timecode_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
                CommitTimecode(textBox);
        }

        private void CommitTimecode(TextBox textBox)
        {
            if (DataContext is not AudioTrimmerViewModel vm)
                return;

            if (ReferenceEquals(textBox, StartTimeTextBox))
                vm.CommitStartTimeText(textBox.Text);
            else if (ReferenceEquals(textBox, EndTimeTextBox))
                vm.CommitEndTimeText(textBox.Text);

            RestoreTimecode(textBox);
            SyncWaveformFromViewModel();
        }

        private void RestoreTimecode(TextBox textBox)
        {
            if (DataContext is not AudioTrimmerViewModel vm)
                return;

            textBox.Text = ReferenceEquals(textBox, StartTimeTextBox)
                ? vm.StartTimeText
                : vm.EndTimeText;
            textBox.CaretIndex = textBox.Text.Length;
        }

        private static string EnsureTimecodeMask(string? value)
        {
            return TimecodeFormatter.TryParse(value, out _)
                ? value!
                : TimecodeFormatter.Zero;
        }

        private static int FindEditablePosition(char[] value, int start, bool forward)
        {
            if (forward)
            {
                for (int index = Math.Max(0, start); index < value.Length; index++)
                {
                    if (char.IsDigit(value[index]))
                        return index;
                }
            }
            else
            {
                for (int index = Math.Min(start, value.Length - 1); index >= 0; index--)
                {
                    if (char.IsDigit(value[index]))
                        return index;
                }
            }

            return -1;
        }

        private void StartThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (DataContext is not AudioTrimmerViewModel || sender is not Thumb thumb)
                return;

            double width = GetSafeCanvasWidth();
            if (width <= 0)
                return;

            double currentLeft = GetSafeCanvasLeft(thumb, 0);
            double rightLeft = Math.Clamp(GetSafeCanvasLeft(EndThumb, width), 0, width);
            double maximumLeft = Math.Max(0, rightLeft - 10);
            double newLeft = Math.Clamp(currentLeft + SafeDelta(e.HorizontalChange), 0, maximumLeft);

            Canvas.SetLeft(thumb, newLeft);
            UpdateSelectionRect();
            UpdateViewModelTimes();
        }

        private void EndThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (DataContext is not AudioTrimmerViewModel || sender is not Thumb thumb)
                return;

            double width = GetSafeCanvasWidth();
            if (width <= 0)
                return;

            double currentLeft = GetSafeCanvasLeft(thumb, width);
            double leftLeft = Math.Clamp(GetSafeCanvasLeft(StartThumb, 0), 0, width);
            double minimumRight = Math.Min(width, leftLeft + 10);
            double newLeft = Math.Clamp(currentLeft + SafeDelta(e.HorizontalChange), minimumRight, width);

            Canvas.SetLeft(thumb, newLeft);
            UpdateSelectionRect();
            UpdateViewModelTimes();
        }

        private void UpdateSelectionRect()
        {
            double width = GetSafeCanvasWidth();
            if (width <= 0)
                return;

            double left = Math.Clamp(GetSafeCanvasLeft(StartThumb, 0), 0, width);
            double right = Math.Clamp(GetSafeCanvasLeft(EndThumb, width), 0, width);
            if (right < left)
                right = left;

            Canvas.SetLeft(StartThumb, left);
            Canvas.SetLeft(EndThumb, right);

            SelectionRect.Width = Math.Max(0, right - left);
            Canvas.SetLeft(SelectionRect, left);

            MaskLeft.Width = Math.Max(0, left);
            MaskRight.Width = Math.Max(0, width - right);
            Canvas.SetLeft(MaskRight, right);
        }

        private void UpdateViewModelTimes()
        {
            double width = GetSafeCanvasWidth();
            if (DataContext is AudioTrimmerViewModel vm && width > 0 && vm.TotalDuration.TotalSeconds > 0)
            {
                double left = Math.Clamp(GetSafeCanvasLeft(StartThumb, 0), 0, width);
                double right = Math.Clamp(GetSafeCanvasLeft(EndThumb, width), left, width);
                double startRatio = Math.Clamp(left / width, 0, 1);
                double endRatio = Math.Clamp(right / width, startRatio, 1);

                vm.StartTime = TimeSpan.FromSeconds(startRatio * vm.TotalDuration.TotalSeconds);
                vm.EndTime = TimeSpan.FromSeconds(endRatio * vm.TotalDuration.TotalSeconds);
            }
        }

        private void WaveformCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SyncWaveformFromViewModel();
        }

        private void SyncWaveformFromViewModel()
        {
            double width = GetSafeCanvasWidth();
            if (width <= 0)
                return;

            if (DataContext is AudioTrimmerViewModel vm && vm.TotalDuration.TotalSeconds > 0)
            {
                double startRatio = Math.Clamp(vm.StartTime.TotalSeconds / vm.TotalDuration.TotalSeconds, 0, 1);
                double endRatio = Math.Clamp(vm.EndTime.TotalSeconds / vm.TotalDuration.TotalSeconds, startRatio, 1);

                Canvas.SetLeft(StartThumb, startRatio * width);
                Canvas.SetLeft(EndThumb, endRatio * width);
                UpdateSelectionRect();
            }
            else
            {
                Canvas.SetLeft(StartThumb, 0);
                Canvas.SetLeft(EndThumb, width);
                UpdateSelectionRect();
            }
        }

        private double GetSafeCanvasWidth()
        {
            double width = WaveformCanvas.ActualWidth;
            return IsFinite(width) && width > 0 ? width : 0;
        }

        private static double GetSafeCanvasLeft(UIElement element, double fallback)
        {
            double value = Canvas.GetLeft(element);
            return IsFinite(value) ? value : fallback;
        }

        private static double SafeDelta(double value) => IsFinite(value) ? value : 0;

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
