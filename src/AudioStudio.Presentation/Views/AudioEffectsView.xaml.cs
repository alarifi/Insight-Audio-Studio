using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class AudioEffectsView : UserControl
    {
        private readonly DispatcherTimer _directionTimer;
        private readonly Random _random = new();
        private double _orbitAngle;
        private double _lineProgress;
        private double _randomTargetX = 66;
        private double _randomTargetY = 66;
        private double _currentX = 66;
        private double _currentY = 66;
        private int _randomHoldTicks;
        private bool _isDirectionDragging;

        public AudioEffectsView()
        {
            InitializeComponent();

            _directionTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };
            _directionTimer.Tick += (_, _) => UpdateDirectionPreview();
            Loaded += (_, _) => _directionTimer.Start();
            Unloaded += (_, _) => _directionTimer.Stop();
        }

        private void FileDropZone_FileSelected(object sender, string e)
        {
            if (DataContext is AudioEffectsViewModel vm)
            {
                vm.LoadFile(e);
                _lineProgress = 0;
                _orbitAngle = 0;
                _currentX = DirectionCanvas.ActualWidth / 2.0;
                _currentY = DirectionCanvas.ActualHeight / 2.0;
                _randomHoldTicks = 0;
                UpdateDirectionPreview();
                _directionTimer.Start();
            }
        }

        private void PlayPreview_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not AudioEffectsViewModel vm)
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

        private void UpdateDirectionPreview()
        {
            if (DataContext is not AudioEffectsViewModel vm || DirectionCanvas.ActualWidth <= 0 || DirectionCanvas.ActualHeight <= 0)
                return;

            const double dotSize = 12;
            double width = DirectionCanvas.ActualWidth;
            double height = DirectionCanvas.ActualHeight;
            double centerX = width / 2.0;
            double centerY = height / 2.0;
            double radius = Math.Min(width, height) / 2.0 - 26.0;
            double speedFactor = Math.Max(0.5, vm.MovementSpeedPercent / 35.0);

            double targetX = centerX;
            double targetY = centerY;

            switch (vm.MovementDirection)
            {
                case "L2R":
                    _lineProgress = (_lineProgress + 0.012 * speedFactor) % 1.0;
                    targetX = 22 + _lineProgress * (width - 44);
                    targetY = centerY + Math.Sin(_lineProgress * Math.PI * 2) * 10.0;
                    break;
                case "R2L":
                    _lineProgress = (_lineProgress + 0.012 * speedFactor) % 1.0;
                    targetX = width - 22 - _lineProgress * (width - 44);
                    targetY = centerY + Math.Sin(_lineProgress * Math.PI * 2) * 10.0;
                    break;
                case "Random":
                    if (_randomHoldTicks <= 0)
                    {
                        double angle = _random.NextDouble() * Math.PI * 2;
                        double rad = radius * (0.65 + _random.NextDouble() * 0.25);
                        _randomTargetX = centerX + Math.Cos(angle) * rad;
                        _randomTargetY = centerY + Math.Sin(angle) * rad;
                        _randomHoldTicks = 8;
                    }
                    else
                    {
                        _randomHoldTicks--;
                    }

                    _currentX += (_randomTargetX - _currentX) * 0.18;
                    _currentY += (_randomTargetY - _currentY) * 0.18;
                    targetX = _currentX;
                    targetY = _currentY;
                    break;
                case "Fixed":
                    targetX = centerX + Math.Clamp(vm.ManualPanPercent / 100.0, -1.0, 1.0) * radius;
                    targetY = centerY;
                    break;
                case "Circular":
                default:
                    _orbitAngle += 0.03 * speedFactor;
                    targetX = centerX + Math.Cos(_orbitAngle) * radius;
                    targetY = centerY + Math.Sin(_orbitAngle) * radius;
                    break;
            }

            Canvas.SetLeft(DirectionDot, targetX - dotSize / 2.0);
            Canvas.SetTop(DirectionDot, targetY - dotSize / 2.0);
        }


        private void DirectionCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is not AudioEffectsViewModel vm)
                return;

            // Direct manipulation intentionally switches to the real manual/fixed mode.
            vm.MovementDirection = "Fixed";
            _isDirectionDragging = true;
            DirectionCanvas.CaptureMouse();
            UpdateManualDirectionFromPoint(e.GetPosition(DirectionCanvas), vm);
            e.Handled = true;
        }

        private void DirectionCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDirectionDragging || e.LeftButton != MouseButtonState.Pressed || DataContext is not AudioEffectsViewModel vm)
                return;

            UpdateManualDirectionFromPoint(e.GetPosition(DirectionCanvas), vm);
            e.Handled = true;
        }

        private void DirectionCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDirectionDragging)
                return;

            if (DataContext is AudioEffectsViewModel vm)
                UpdateManualDirectionFromPoint(e.GetPosition(DirectionCanvas), vm);

            _isDirectionDragging = false;
            DirectionCanvas.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void DirectionCanvas_LostMouseCapture(object sender, MouseEventArgs e)
        {
            _isDirectionDragging = false;
        }

        private void UpdateManualDirectionFromPoint(Point point, AudioEffectsViewModel vm)
        {
            const double dotSize = 12;
            double width = Math.Max(DirectionCanvas.ActualWidth, DirectionCanvas.Width);
            double height = Math.Max(DirectionCanvas.ActualHeight, DirectionCanvas.Height);
            double centerX = width / 2.0;
            double centerY = height / 2.0;
            double radius = Math.Max(1.0, Math.Min(width, height) / 2.0 - 26.0);
            double x = Math.Clamp(point.X, centerX - radius, centerX + radius);

            vm.ManualPanPercent = (int)Math.Round(((x - centerX) / radius) * 100.0);
            Canvas.SetLeft(DirectionDot, x - dotSize / 2.0);
            Canvas.SetTop(DirectionDot, centerY - dotSize / 2.0);
        }

        private static string? GetPreviewPath(AudioEffectsViewModel vm)
        {
            if (!string.IsNullOrWhiteSpace(vm.FinalOutputPathDisplay) && System.IO.File.Exists(vm.FinalOutputPathDisplay))
            {
                return vm.FinalOutputPathDisplay;
            }

            return vm.SelectedFilePath;
        }
    }
}
