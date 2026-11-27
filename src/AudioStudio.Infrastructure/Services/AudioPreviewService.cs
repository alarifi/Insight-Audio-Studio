using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;

namespace AudioStudio.Infrastructure.Services
{
    public class AudioPreviewService : IAudioPreviewService
    {
        private readonly string _ffmpegPath;
        private readonly string _tempDirectory;

        public AudioPreviewService(IStorageService storageService)
        {
            var toolsDir = storageService.GetToolsDirectory();
            _ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffmpeg.exe");
            
            _tempDirectory = Path.Combine(Path.GetTempPath(), "InsightAudioStudio", "Previews");
            if (!Directory.Exists(_tempDirectory))
            {
                Directory.CreateDirectory(_tempDirectory);
            }
        }

        public async Task<string> CreatePreviewSegmentAsync(string inputPath, string outputPath, double startSeconds, double durationSeconds, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input audio file not found", inputPath);

            // Fast seek using -ss before -i, and copy codec if we just want a segment. 
            // BUT wait, this method is for extracting a RAW segment, NOT with effects.
            // Wait, we need to apply effects to the preview. The VM should extract a short segment, then apply effects to it.
            // Or this service extracts a 15s segment as WAV, which the VM then passes to EnhancementService.
            
            var args = $"-y -ss {startSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} -t {durationSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} -i \"{inputPath}\" -c:a pcm_s16le \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath)) throw new Exception("FFmpeg failed to create preview segment.");
            return outputPath;
        }

        public void CleanupPreviewFiles()
        {
            try
            {
                if (Directory.Exists(_tempDirectory))
                {
                    var files = Directory.GetFiles(_tempDirectory);
                    foreach (var file in files)
                    {
                        try { File.Delete(file); } catch { /* Ignore locked files */ }
                    }
                }
            }
            catch { }
        }

        private static async Task<string> RunProcessAsync(string exePath, string arguments, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = psi };
            var outputBuilder = new System.Text.StringBuilder();
            var errorBuilder = new System.Text.StringBuilder();

            process.OutputDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"External tool failed with exit code {process.ExitCode}.{Environment.NewLine}" + errorBuilder.ToString().Trim());
            }

            return outputBuilder.ToString();
        }
    }
}
