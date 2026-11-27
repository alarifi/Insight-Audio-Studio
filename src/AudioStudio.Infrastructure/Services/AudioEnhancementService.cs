using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public class AudioEnhancementService : IAudioEnhancementService
    {
        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;

        public AudioEnhancementService(IStorageService storageService)
        {
            var toolsDir = storageService.GetToolsDirectory();
            _ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffmpeg.exe");
            _ffprobePath = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffprobe.exe");
        }

        public async Task<AudioAnalysisResult> AnalyzeAudioAsync(string inputPath, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath))
                throw new FileNotFoundException("Input audio file was not found.", inputPath);

            var args = $"-hide_banner -i \"{inputPath}\" -af ebur128=framelog=verbose:peak=true -f null -";
            var result = new AudioAnalysisResult { IntegratedLoudnessLufs = -14.0, TruePeakDbfs = -1.0, SuggestedGainDb = 0 };

            try
            {
                var output = await RunProcessAndGetErrorStreamAsync(_ffmpegPath, args, cancellationToken);
                
                // Parse FFmpeg ebur128 output
                // Example output lines:
                // [Parsed_ebur128_0 @ ...] Summary:
                //   Integrated loudness:
                //     I:         -24.5 LUFS
                //   True peak:
                //     Peak:       -5.3 dBFS
                
                var lines = output.Split('\n');
                foreach (var line in lines)
                {
                    if (line.Contains("I:") && line.Contains("LUFS"))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lufs))
                        {
                            result.IntegratedLoudnessLufs = lufs;
                        }
                    }
                    else if (line.Contains("Peak:") && line.Contains("dBFS"))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var peak))
                        {
                            result.TruePeakDbfs = peak;
                        }
                    }
                }

                // Suggest gain to hit -14 LUFS (standard for many platforms) without clipping
                double targetLufs = -14.0;
                double gainDiff = targetLufs - result.IntegratedLoudnessLufs;
                
                // Cap the gain so we don't clip too hard before the limiter
                double safeGain = Math.Min(gainDiff, Math.Abs(result.TruePeakDbfs) + 3.0); // Allow max 3dB into limiter
                if (safeGain < 0) safeGain = 0; // Don't reduce if it's already loud, let the normalizer handle it or user choice.
                
                result.SuggestedGainDb = Math.Round(safeGain, 1);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // Fallback safe values if analysis fails
                result.IntegratedLoudnessLufs = -18.0;
                result.SuggestedGainDb = 3.0;
            }

            return result;
        }

        public async Task<string> EnhanceAudioAsync(
            string inputPath,
            string outputPath,
            AudioEnhancementSettings settings,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input audio file not found", inputPath);
            progress?.Report(0);

            var filters = new System.Collections.Generic.List<string>();

            // 1. Noise Reduction
            if (settings.EnableNoiseReduction)
            {
                // afftdn provides good FFT noise reduction. nt (noise reduction amount) ranges 0 to 90.
                double nr = Math.Clamp((settings.NoiseReductionPercent / 100.0) * 90.0, 0.01, 90.0);
                filters.Add($"afftdn=nf=-25:nr={nr.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            }

            // 2. Hum Removal
            if (settings.EnableHumRemoval)
            {
                // Simple notch filter for mains hum
                filters.Add($"anequalizer=c0 f={settings.HumRemovalFreq} w=5 g=-30|c1 f={settings.HumRemovalFreq} w=5 g=-30");
            }

            // 3. Declick (if enabled)
            if (settings.EnableDeclick)
            {
                // FFmpeg adeclick: lower threshold = stronger click detection.
                // Map the UI strength (0..100) to a valid conservative-to-strong range (10..1).
                double threshold = 10.0 - (Math.Clamp(settings.DeclickPercent, 0, 100) / 100.0) * 9.0;
                filters.Add($"adeclick=w=55:o=75:a=2:t={threshold.ToString(System.Globalization.CultureInfo.InvariantCulture)}:b=2:m=s");
            }

            // 4. Vocal Clarity (Presence boost & highpass)
            if (settings.EnableVocalClarity)
            {
                double boost = (settings.VocalClarityPercent / 100.0) * 6.0; // Max +6dB presence
                filters.Add($"highpass=f=80,anequalizer=c0 f=3000 w=2000 g={boost.ToString(System.Globalization.CultureInfo.InvariantCulture)}|c1 f=3000 w=2000 g={boost.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            }

            // 5. Manual / Auto Gain
            double gainToApply = settings.ManualGainDb;
            if (settings.AutoGain)
            {
                // In a real scenario, the VM analyzes and sets ManualGainDb, or we do it here. 
                // We'll trust the VM set the correct ManualGainDb based on the analysis.
            }
            
            if (gainToApply != 0.0)
            {
                filters.Add($"volume={gainToApply.ToString(System.Globalization.CultureInfo.InvariantCulture)}dB");
            }

            // 6. Channel Balance (-1 to 1)
            if (Math.Abs(settings.ChannelBalance) > 0.01)
            {
                // Balance filter. 
                double right = (settings.ChannelBalance + 1) / 2.0; // if bal = -1, right=0. if bal=1, right=1
                double left = 1.0 - right;
                filters.Add($"pan=stereo|c0={left.ToString(System.Globalization.CultureInfo.InvariantCulture)}*c0|c1={right.ToString(System.Globalization.CultureInfo.InvariantCulture)}*c1");
            }

            // 7. Loudness Normalization
            if (settings.NormalizeLoudness)
            {
                filters.Add("loudnorm=I=-14:LRA=11:TP=-1.0");
            }

            // 8. Limiter
            if (settings.ApplyLimiter && !settings.NormalizeLoudness) // loudnorm has its own limiter
            {
                filters.Add("alimiter=level_in=1:level_out=1:limit=0.95:attack=5:release=50");
            }

            string af = filters.Count > 0 ? $"-af \"{string.Join(",", filters)}\"" : "";
            
            // Keep quality (e.g. 320k mp3 or PCM for wav)
            string codecArg = outputPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? "-c:a libmp3lame -b:a 320k" :
                              outputPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? "-c:a pcm_s16le" :
                              "-c:a aac -b:a 256k";

            double durationSeconds = await TryGetDurationSecondsAsync(inputPath, cancellationToken);
            var args = $"-y -i \"{inputPath}\" {af} {codecArg} -progress pipe:1 -nostats \"{outputPath}\"";

            try
            {
                await RunProcessWithProgressAsync(_ffmpegPath, args, durationSeconds, progress, cancellationToken);
            }
            catch
            {
                TryDeletePartialOutput(outputPath);
                throw;
            }

            if (!File.Exists(outputPath))
            {
                throw new Exception("FFmpeg failed to enhance audio file.");
            }

            progress?.Report(100);
            return outputPath;
        }

        private async Task<double> TryGetDurationSecondsAsync(string inputPath, CancellationToken cancellationToken)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _ffprobePath,
                    Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{inputPath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = new Process { StartInfo = psi };
                process.Start();
                using var registration = cancellationToken.Register(() =>
                {
                    try
                    {
                        if (!process.HasExited) process.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Best-effort cancellation cleanup only.
                    }
                });
                string output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
                await process.WaitForExitAsync(cancellationToken);
                return double.TryParse(output.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds)
                    ? seconds
                    : 0;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return 0;
            }
        }

        private static async Task RunProcessWithProgressAsync(
            string exePath,
            string arguments,
            double durationSeconds,
            IProgress<int>? progress,
            CancellationToken cancellationToken)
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

            using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            var errorBuilder = new System.Text.StringBuilder();
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null) errorBuilder.AppendLine(e.Data);
            };

            process.Start();
            process.BeginErrorReadLine();

            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Cancellation cleanup must not mask the requested cancellation.
                }
            });

            progress?.Report(2);
            while (!process.StandardOutput.EndOfStream)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string? line = await process.StandardOutput.ReadLineAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.StartsWith("out_time=", StringComparison.OrdinalIgnoreCase) && durationSeconds > 0)
                {
                    string raw = line.Substring("out_time=".Length).Trim();
                    if (TimeSpan.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, out var elapsed))
                    {
                        int percent = (int)Math.Round((elapsed.TotalSeconds / durationSeconds) * 100.0);
                        progress?.Report(Math.Clamp(percent, 2, 98));
                    }
                }
            }

            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"External tool failed with exit code {process.ExitCode}.{Environment.NewLine}" + errorBuilder.ToString().Trim());
            }
        }

        private static void TryDeletePartialOutput(string outputPath)
        {
            try
            {
                if (File.Exists(outputPath)) File.Delete(outputPath);
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }

        private static async Task<string> RunProcessAndGetErrorStreamAsync(string exePath, string arguments, CancellationToken cancellationToken)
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
            var errorBuilder = new System.Text.StringBuilder();

            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Cancellation cleanup must not mask the requested cancellation.
                }
            });

            await process.WaitForExitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            // FFmpeg logs to standard error even for info/warnings
            return errorBuilder.ToString();
        }


    }
}
