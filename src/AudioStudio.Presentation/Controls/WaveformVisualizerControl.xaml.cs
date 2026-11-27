using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AudioStudio.Presentation.Controls
{
    public partial class WaveformVisualizerControl : UserControl
    {
        private DispatcherTimer? _animTimer;
        private Random _rnd = new();
        private bool _isPlaying = false;
        private double _phase = 0;

        public WaveformVisualizerControl()
        {
            InitializeComponent();
            Loaded += (s, e) => StartAnimation();
        }

        private void WaveCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_isPlaying) DrawAnimatedFrame(); else DrawStaticWaveform();
        }

        public void LoadAudioFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                DrawStaticWaveform();
            }
        }

        public void StartAnimation()
        {
            _isPlaying = true;
            if (_animTimer == null)
            {
                _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                _animTimer.Tick += (s, e) => DrawAnimatedFrame();
            }
            _animTimer.Start();
        }

        public void StopAnimation()
        {
            _isPlaying = false;
            _animTimer?.Stop();
            DrawStaticWaveform();
        }

        private void DrawStaticWaveform()
        {
            if (WaveCanvas == null || WaveCanvas.ActualWidth <= 0 || WaveCanvas.ActualHeight <= 0) return;
            WaveCanvas.Children.Clear();

            double width = WaveCanvas.ActualWidth;
            double height = WaveCanvas.ActualHeight;
            double midY = height / 2;

            int bars = (int)(width / 6);
            for (int i = 0; i < bars; i++)
            {
                double x = i * 6 + 2;
                double amp = Math.Sin(i * 0.15) * Math.Cos(i * 0.05) * (height * 0.35) + (height * 0.1);
                amp = Math.Abs(amp);

                var line = new Line
                {
                    X1 = x, Y1 = midY - amp,
                    X2 = x, Y2 = midY + amp,
                    Stroke = new LinearGradientBrush(
                        (Color)ColorConverter.ConvertFromString("#00F2FE"),
                        (Color)ColorConverter.ConvertFromString("#4FACFE"),
                        90),
                    StrokeThickness = 3,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    Opacity = 0.7
                };
                WaveCanvas.Children.Add(line);
            }
        }

        private void DrawAnimatedFrame()
        {
            if (WaveCanvas == null || WaveCanvas.ActualWidth <= 0 || WaveCanvas.ActualHeight <= 0) return;
            WaveCanvas.Children.Clear();

            _phase += 0.2;
            double width = WaveCanvas.ActualWidth;
            double height = WaveCanvas.ActualHeight;
            double midY = height / 2;

            int bars = (int)(width / 6);
            for (int i = 0; i < bars; i++)
            {
                double x = i * 6 + 2;
                double amp = Math.Abs(Math.Sin(i * 0.15 + _phase) * Math.Cos(i * 0.08 - _phase) * (height * 0.45)) + 4;

                var line = new Line
                {
                    X1 = x, Y1 = midY - amp,
                    X2 = x, Y2 = midY + amp,
                    Stroke = new LinearGradientBrush(
                        (Color)ColorConverter.ConvertFromString("#00F2FE"),
                        (Color)ColorConverter.ConvertFromString("#00E676"),
                        90),
                    StrokeThickness = 3,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeStartLineCap = PenLineCap.Round
                };
                WaveCanvas.Children.Add(line);
            }
        }
    }
}
