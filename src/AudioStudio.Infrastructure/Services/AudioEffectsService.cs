using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public class AudioEffectsService : IAudioEffectsService
    {
        private readonly string _ffmpegPath;

        public AudioEffectsService(IStorageService storageService)
        {
            var toolsDir = storageService.GetToolsDirectory();
            _ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffmpeg.exe");
        }

        public async Task<string> ApplyEffectsAsync(string inputPath, string outputPath, AudioEffectSettings settings, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input audio file not found", inputPath);

            var wetFilters = new System.Collections.Generic.List<string>();
            double effectStrength = settings.EffectStrengthPercent / 100.0;

            double manualPan = Math.Clamp(settings.ManualPanPercent / 100.0, -1.0, 1.0);
            if (!string.Equals(settings.MovementDirection, "Fixed", StringComparison.OrdinalIgnoreCase))
            {
                double hz = 0.1 + (settings.MovementSpeedPercent / 100.0) * 1.5;
                string amount = effectStrength.ToString(CultureInfo.InvariantCulture);
                string hzValue = hz.ToString(CultureInfo.InvariantCulture);

                wetFilters.Add(settings.MovementDirection switch
                {
                    "L2R" => $"apulsator=hz={hzValue}:amount={amount}:offset_l=0.0:offset_r=1.0",
                    "R2L" => $"apulsator=hz={hzValue}:amount={amount}:offset_l=1.0:offset_r=0.0",
                    "Random" => $"apulsator=hz={hzValue}:amount={amount}:offset_l=0.35:offset_r=0.65",
                    _ => $"apulsator=hz={hzValue}:amount={amount}"
                });
            }

            if (settings.StereoWidthPercent != 100)
            {
                double width = settings.StereoWidthPercent / 100.0;
                wetFilters.Add($"extrastereo=m={width.ToString(CultureInfo.InvariantCulture)}");
            }

            if (settings.EchoDepthPercent > 0)
            {
                double delay = 200 + (settings.RoomSizePercent / 100.0) * 800;
                double decay = (settings.EchoDepthPercent / 100.0) * 0.8;
                wetFilters.Add(
                    $"aecho=0.8:0.9:{delay.ToString(CultureInfo.InvariantCulture)}:{decay.ToString(CultureInfo.InvariantCulture)}");
            }

            if (settings.PresetName == "Bass Boost" || settings.EffectStrengthPercent > 80)
            {
                double bassGain = effectStrength * 10;
                wetFilters.Add($"bass=g={bassGain.ToString(CultureInfo.InvariantCulture)}:f=100");
            }

            if (settings.PresetName.Contains("Reverb", StringComparison.OrdinalIgnoreCase) ||
                settings.PresetName.Contains("Hall", StringComparison.OrdinalIgnoreCase) ||
                settings.PresetName.Contains("Room", StringComparison.OrdinalIgnoreCase) ||
                settings.PresetName.Contains("Space", StringComparison.OrdinalIgnoreCase))
            {
                double roomDelay = settings.PresetName.Contains("Hall", StringComparison.OrdinalIgnoreCase) ? 600 :
                                   settings.PresetName.Contains("Room", StringComparison.OrdinalIgnoreCase) ? 150 : 300;
                double decay = settings.PresetName.Contains("Hall", StringComparison.OrdinalIgnoreCase) ? 0.6 : 0.4;
                wetFilters.Add(
                    $"aecho=0.8:0.88:{roomDelay.ToString(CultureInfo.InvariantCulture)}:{decay.ToString(CultureInfo.InvariantCulture)}");
            }

            wetFilters.Add("alimiter=level_in=1:level_out=1:limit=0.95:attack=5:release=50");

            string wetChain = wetFilters.Count > 0 ? string.Join(",", wetFilters) : "anull";
            double dry = Math.Clamp(settings.OriginalLevelPercent / 100.0, 0.0, 1.0);
            double wet = Math.Clamp(settings.EffectLevelPercent / 100.0, 0.0, 1.0);

            // Build the dry/wet graph from one stereo working signal. In manual/fixed
            // mode the pan is applied before the split so it affects the complete source,
            // not only the wet branch.
            string sourceChain = "aformat=channel_layouts=stereo";
            if (string.Equals(settings.MovementDirection, "Fixed", StringComparison.OrdinalIgnoreCase) && Math.Abs(manualPan) > 0.0001)
            {
                sourceChain += $",stereotools=balance_out={manualPan.ToString(CultureInfo.InvariantCulture)}:bmode_out=power";
            }

            string filterComplex =
                $"[0:a]{sourceChain},asplit=2[drysrc][wetsrc];" +
                $"[wetsrc]{wetChain}[wetfx];" +
                $"[drysrc][wetfx]amix=inputs=2:weights={dry.ToString(CultureInfo.InvariantCulture)} {wet.ToString(CultureInfo.InvariantCulture)}:normalize=0:duration=first[outa]";

            string codecArg = outputPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? "-c:a libmp3lame -b:a 320k" :
                              outputPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? "-c:a pcm_s16le" :
                              "-c:a aac -b:a 256k";

            string args = $"-y -i \"{inputPath}\" -filter_complex \"{filterComplex}\" -map \"[outa]\" {codecArg} \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath))
            {
                throw new Exception("FFmpeg failed to apply effects.");
            }

            return outputPath;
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
            var outputBuilder = new StringBuilder();
            var errorBuilder = new StringBuilder();

            process.OutputDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"External tool failed with exit code {process.ExitCode}.{Environment.NewLine}{errorBuilder.ToString().Trim()}");
            }

            return outputBuilder.ToString();
        }
    }
}
