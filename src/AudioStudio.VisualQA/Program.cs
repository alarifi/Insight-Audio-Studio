using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudioStudio.Presentation;
using AudioStudio.Presentation.Services;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.VisualQA
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            Console.WriteLine("==================================================");
            Console.WriteLine("Starting Insight Audio Studio Visual QA Runner...");
            Console.WriteLine("==================================================");

            string projectRoot = FindProjectRoot();
            string qaBaseDir = Path.Combine(projectRoot, "QA", "VisualVerification");
            string arabicDir = Path.Combine(qaBaseDir, "Arabic");
            string englishDir = Path.Combine(qaBaseDir, "English");
            string afterArabicDir = Path.Combine(projectRoot, "Verification", "Final_UI_Audit", "After", "Arabic");
            string afterEnglishDir = Path.Combine(projectRoot, "Verification", "Final_UI_Audit", "After", "English");

            Directory.CreateDirectory(arabicDir);
            Directory.CreateDirectory(englishDir);
            Directory.CreateDirectory(afterArabicDir);
            Directory.CreateDirectory(afterEnglishDir);

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Load primary merged dictionaries
            var themeDict = new ResourceDictionary { Source = new Uri("pack://application:,,,/AudioStudio.Presentation;component/Themes/DarkGlassTheme.xaml", UriKind.Absolute) };
            var iconDict = new ResourceDictionary { Source = new Uri("pack://application:,,,/AudioStudio.Presentation;component/Assets/Icons.xaml", UriKind.Absolute) };
            var langDict = new ResourceDictionary { Source = new Uri("pack://application:,,,/AudioStudio.Presentation;component/Resources/Lang.ar-SA.xaml", UriKind.Absolute) };

            app.Resources.MergedDictionaries.Add(themeDict);
            app.Resources.MergedDictionaries.Add(iconDict);
            app.Resources.MergedDictionaries.Add(langDict);

            try
            {
                RunVisualCapture(arabicDir, "ar-SA");
                RunVisualCapture(englishDir, "en-US");

                // Mirror all captures into Verification\Final_UI_Audit\After
                foreach (var file in Directory.GetFiles(arabicDir, "*.png"))
                {
                    File.Copy(file, Path.Combine(afterArabicDir, Path.GetFileName(file)), true);
                }
                foreach (var file in Directory.GetFiles(englishDir, "*.png"))
                {
                    File.Copy(file, Path.Combine(afterEnglishDir, Path.GetFileName(file)), true);
                }

                Console.WriteLine("\n[SUCCESS] All Visual QA screenshots captured successfully.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n[ERROR] Visual QA capture failed: {ex}");
                return 1;
            }
            finally
            {
                app.Shutdown();
            }
        }

        private static string FindProjectRoot()
        {
            var current = new DirectoryInfo(AppContext.BaseDirectory);
            while (current != null)
            {
                if (File.Exists(Path.Combine(current.FullName, "AudioStudio.sln")))
                    return current.FullName;
                current = current.Parent;
            }

            string workingDirectory = Directory.GetCurrentDirectory();
            if (File.Exists(Path.Combine(workingDirectory, "AudioStudio.sln")))
                return workingDirectory;

            throw new DirectoryNotFoundException("Could not locate AudioStudio.sln for Visual QA output.");
        }

        private static void RunVisualCapture(string outputDir, string langCode)
        {
            bool isArabic = langCode.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
            Console.WriteLine($"\n--- Capturing Language: {langCode} (Output: {outputDir}) ---");

            var window = new MainWindow();
            window.Width = 1140;
            window.Height = 700;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -3000; // Place off-screen so user's monitor is undisturbed
            window.Top = -3000;

            var vm = window.DataContext as MainViewModel;
            if (vm == null)
            {
                throw new InvalidOperationException("MainWindow DataContext is not MainViewModel.");
            }

            var langItem = vm.AvailableLanguages.FirstOrDefault(l => l.Code.Equals(langCode, StringComparison.OrdinalIgnoreCase));
            if (langItem != null)
            {
                vm.SelectedLanguage = langItem;
            }
            LanguageService.SetLanguage(langCode);
            window.FlowDirection = isArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            window.Show();
            PumpDispatcher();

            Visual rootVisual = (Visual)VisualTreeHelper.GetChild(window, 0);

            void CaptureCurrent(string filename)
            {
                PumpDispatcher();
                Thread.Sleep(100);
                PumpDispatcher();

                string filePath = Path.Combine(outputDir, filename);
                SaveVisualToPng(rootVisual, 1140, 700, filePath);
                Console.WriteLine($"  Captured: {filename} ({new FileInfo(filePath).Length / 1024} KB)");
            }

            // 1. Home
            vm.NavigateCommand.Execute("Home");
            CaptureCurrent("01_Home.png");

            // 2. Dashboard
            vm.NavigateCommand.Execute("Dashboard");
            CaptureCurrent("02_Dashboard.png");

            // 3. AudioRepair
            vm.NavigateCommand.Execute("AudioRepair");
            CaptureCurrent("03_AudioRepair.png");

            // 4. Converter (Empty)
            vm.NavigateCommand.Execute("Converter");
            CaptureCurrent("04_Converter_Empty.png");

            // 4b. Converter (Batch)
            string tempDir = Path.Combine(Path.GetTempPath(), "InsightVisualQA");
            Directory.CreateDirectory(tempDir);
            var testFiles = new List<string>();
            for (int i = 1; i <= 9; i++)
            {
                string p = Path.Combine(tempDir, $"Voiceover_Take{i}.wav");
                CreateValidWav(p, 3);
                testFiles.Add(p);
            }

            vm.ConverterVM.ClearSelectionCommand.Execute(null);
            vm.ConverterVM.AddFiles(testFiles.Take(3).ToArray());
            CaptureCurrent("04_Converter_Batch.png");

            // 4c. Audio Repair with a fresh 3-file batch.
            vm.NavigateCommand.Execute("AudioRepair");
            vm.AudioRepairVM.ClearSelectionCommand.Execute(null);
            vm.AudioRepairVM.AddFiles(testFiles.Take(3).ToArray());
            CaptureCurrent("03_AudioRepair_Batch.png");

            // 5. Spatial Audio / Audio Effects
            vm.NavigateCommand.Execute("SpatialAudio");
            CaptureCurrent("05_AudioEffects.png");
            vm.SpatialAudioVM.LoadFile(testFiles[0]);
            vm.SpatialAudioVM.MovementDirection = "Fixed";
            vm.SpatialAudioVM.ManualPanPercent = 65;
            CaptureCurrent("05_AudioEffects_ManualPan.png");

            // 6. Audio Enhancement (Empty)
            vm.NavigateCommand.Execute("Enhancement");
            vm.EnhancementVM.ClearSelectionCommand.Execute(null);
            CaptureCurrent("06_AudioEnhancement_Empty.png");

            // 6b. Audio Enhancement (Batch with 9 files)
            vm.EnhancementVM.LoadFiles(testFiles.ToArray());
            if (vm.EnhancementVM.BatchItems.Count >= 9)
            {
                vm.EnhancementVM.BatchItems[0].StatusText = isArabic ? "مكتمل" : "Completed";
                vm.EnhancementVM.BatchItems[0].StatusKind = "Completed";
                vm.EnhancementVM.BatchItems[0].ProgressValue = 100;
                vm.EnhancementVM.BatchItems[1].StatusText = isArabic ? "مكتمل" : "Completed";
                vm.EnhancementVM.BatchItems[1].StatusKind = "Completed";
                vm.EnhancementVM.BatchItems[1].ProgressValue = 100;
                vm.EnhancementVM.BatchItems[2].StatusText = isArabic ? "جارٍ المعالجة..." : "Processing...";
                vm.EnhancementVM.BatchItems[2].StatusKind = "Processing";
                vm.EnhancementVM.BatchItems[2].ProgressValue = 68;
                for (int i = 3; i < vm.EnhancementVM.BatchItems.Count; i++)
                {
                    vm.EnhancementVM.BatchItems[i].StatusText = isArabic ? "في الانتظار" : "Waiting";
                    vm.EnhancementVM.BatchItems[i].StatusKind = "Waiting";
                    vm.EnhancementVM.BatchItems[i].ProgressValue = 0;
                }
            }
            CaptureCurrent("06_AudioEnhancement_Batch.png");

            // 7. Audio Trimmer
            vm.NavigateCommand.Execute("Trim");
            CaptureCurrent("07_AudioTrimmer.png");

            // 8. Audio Merger
            vm.NavigateCommand.Execute("Merge");
            CaptureCurrent("08_AudioMerger.png");

            // 9. Cover Art (Empty)
            vm.NavigateCommand.Execute("CoverArt");
            CaptureCurrent("09_CoverArt_Empty.png");

            // 9b. Cover Art (Loaded & Selected item showing dark row + cyan border highlight)
            vm.CoverArtVM.BatchItems.Clear();
            var coverItem1 = new CoverArtBatchItem { AudioPath = @"C:\Music\Album_Track01.flac" };
            var coverItem2 = new CoverArtBatchItem { AudioPath = @"C:\Music\Album_Track02.flac" };
            var coverItem3 = new CoverArtBatchItem { AudioPath = @"C:\Music\Album_Track03.flac" };
            vm.CoverArtVM.BatchItems.Add(coverItem1);
            vm.CoverArtVM.BatchItems.Add(coverItem2);
            vm.CoverArtVM.BatchItems.Add(coverItem3);
            vm.CoverArtVM.SelectedBatchItem = coverItem2;
            CaptureCurrent("09_CoverArt_Selected.png");

            // 10. Metadata Manager (Empty)
            vm.NavigateCommand.Execute("Metadata");
            CaptureCurrent("10_MetadataManager_Empty.png");

            // 10b. Metadata Manager (Loaded file)
            vm.MetadataVM.Files.Clear();
            var metaFile1 = new MetadataFileItem
            {
                FilePath = @"C:\Library\Classical_Symphony.flac",
                FileName = "Classical_Symphony.flac",
                Extension = "FLAC",
                Duration = "00:08:45",
                Bitrate = "940 kbps",
                SampleRate = "48.0 kHz",
                Channels = "2",
                Codec = "FLAC",
                IsSelected = true,
                Status = isArabic ? "جاهز" : "Ready"
            };
            var metaFile2 = new MetadataFileItem
            {
                FilePath = @"C:\Library\Acoustic_Guitar.wav",
                FileName = "Acoustic_Guitar.wav",
                Extension = "WAV",
                Duration = "00:03:20",
                Bitrate = "1411 kbps",
                SampleRate = "44.1 kHz",
                Channels = "2",
                Codec = "PCM",
                IsSelected = false,
                Status = isArabic ? "جاهز" : "Ready"
            };
            vm.MetadataVM.Files.Add(metaFile1);
            vm.MetadataVM.Files.Add(metaFile2);
            vm.MetadataVM.SelectedFile = metaFile1;
            CaptureCurrent("10_MetadataManager_Loaded.png");

            // 11. Settings (showing new Output Directory card)
            vm.NavigateCommand.Execute("Settings");
            CaptureCurrent("11_Settings.png");

            // 12. About
            vm.NavigateCommand.Execute("About");
            CaptureCurrent("12_About.png");

            window.Close();
            PumpDispatcher();
        }

        private static void CreateValidWav(string path, int durationSeconds = 3)
        {
            int sampleRate = 44100;
            short channels = 2;
            short bitsPerSample = 16;
            int byteRate = sampleRate * channels * (bitsPerSample / 8);
            short blockAlign = (short)(channels * (bitsPerSample / 8));
            int dataSize = byteRate * durationSeconds;
            int fileSize = 36 + dataSize;

            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(fileSize);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write(channels);
            writer.Write(sampleRate);
            writer.Write(byteRate);
            writer.Write(blockAlign);
            writer.Write(bitsPerSample);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            byte[] silence = new byte[1024];
            int remaining = dataSize;
            while (remaining > 0)
            {
                int toWrite = Math.Min(remaining, silence.Length);
                writer.Write(silence, 0, toWrite);
                remaining -= toWrite;
            }
        }

        private static void SaveVisualToPng(Visual visual, int width, int height, string filePath)
        {
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            using var stream = File.Create(filePath);
            encoder.Save(stream);
        }

        private static void PumpDispatcher()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(
                DispatcherPriority.Render,
                new DispatcherOperationCallback(f =>
                {
                    ((DispatcherFrame)f).Continue = false;
                    return null;
                }),
                frame);
            Dispatcher.PushFrame(frame);
        }
    }
}
