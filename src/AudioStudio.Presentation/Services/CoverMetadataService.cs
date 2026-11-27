using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.Services
{
    public class CoverMetadataService
    {
        private readonly IStorageService _storageService;
        private readonly IAudioProcessorService _audioProcessor;

        public CoverMetadataService(IStorageService storageService, IAudioProcessorService audioProcessor)
        {
            _storageService = storageService;
            _audioProcessor = audioProcessor;
        }

        public async Task<CoverArtModel> AnalyzeAsync(string audioPath, CancellationToken cancellationToken = default)
        {
            var info = await _audioProcessor.GetStreamInfoAsync(audioPath, cancellationToken);
            var model = new CoverArtModel
            {
                AudioPath = audioPath,
                AudioFileName = Path.GetFileName(audioPath),
                AudioFormat = Path.GetExtension(audioPath).TrimStart('.').ToUpperInvariant(),
                AudioSize = FormatBytes(File.Exists(audioPath) ? new FileInfo(audioPath).Length : 0),
                Duration = TimeSpan.FromSeconds(info.DurationSeconds).ToString(@"hh\:mm\:ss"),
                SampleRate = info.SampleRate > 0 ? $"{info.SampleRate / 1000.0:F1} kHz" : Translator.GetString("NotAvailable", "غير متوفر"),
                Channels = info.Channels > 0 ? info.Channels.ToString() : Translator.GetString("NotAvailable", "غير متوفر"),
                Bitrate = info.Bitrate > 0 ? $"{info.Bitrate} kbps" : Translator.GetString("NotAvailable", "غير متوفر")
            };

            var probe = await ProbeAsync(audioPath, cancellationToken);
            if (probe.HasCover)
            {
                model.HasEmbeddedCover = true;
                model.CoverDimensions = probe.CoverDimensions;
                model.CoverType = probe.CoverType;
                model.CoverSize = probe.CoverSize;
                model.Codec = probe.AudioCodec;
            }
            else
            {
                model.HasEmbeddedCover = false;
                model.Codec = probe.AudioCodec;
            }

            return model;
        }

        public async Task<CoverPreviewModel> ExtractEmbeddedCoverPreviewAsync(string audioPath, CancellationToken cancellationToken = default)
        {
            var probe = await ProbeAsync(audioPath, cancellationToken);
            var preview = new CoverPreviewModel
            {
                SourcePath = audioPath,
                Width = probe.CoverWidth,
                Height = probe.CoverHeight,
                Dpi = "96",
                AspectRatio = probe.CoverWidth > 0 && probe.CoverHeight > 0
                    ? $"{probe.CoverWidth}:{probe.CoverHeight}"
                    : string.Empty
            };

            if (!probe.HasCover)
                return preview;

            var tempFolder = _storageService.GetTempDirectory();
            Directory.CreateDirectory(tempFolder);
            string ext = string.Equals(probe.CoverType, "PNG", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
            string tempPath = Path.Combine(tempFolder, $"cover_preview_{Guid.NewGuid():N}{ext}");

            string ffmpeg = Path.Combine(_storageService.GetToolsDirectory(), "ffmpeg.exe");
            if (!File.Exists(ffmpeg))
                throw new FileNotFoundException("ffmpeg.exe was not found.", ffmpeg);

            string args = $"-y -i \"{audioPath}\" -map 0:v:0 -c copy \"{tempPath}\"";
            await RunProcessAsync(ffmpeg, args, cancellationToken);

            if (File.Exists(tempPath))
            {
                preview.EmbeddedPreviewPath = tempPath;
                preview.ProcessedPath = tempPath;
            }

            return preview;
        }

        private async Task<ProbeResult> ProbeAsync(string audioPath, CancellationToken cancellationToken)
        {
            string ffprobe = Path.Combine(_storageService.GetToolsDirectory(), "ffprobe.exe");
            if (!File.Exists(ffprobe))
                throw new FileNotFoundException("ffprobe.exe was not found.", ffprobe);

            var args = $"-v quiet -print_format json -show_format -show_streams \"{audioPath}\"";
            var output = await RunProcessAsync(ffprobe, args, cancellationToken);

            var result = new ProbeResult();
            using var doc = JsonDocument.Parse(output);
            if (doc.RootElement.TryGetProperty("format", out var formatProp))
            {
                if (formatProp.TryGetProperty("bit_rate", out var brProp) && int.TryParse(brProp.GetString(), out var bitrate))
                    result.Bitrate = bitrate / 1000;
            }

            if (doc.RootElement.TryGetProperty("streams", out var streams))
            {
                foreach (var stream in streams.EnumerateArray())
                {
                    if (!stream.TryGetProperty("codec_type", out var codecType))
                        continue;

                    var codec = codecType.GetString() ?? string.Empty;
                    if (codec.Equals("audio", StringComparison.OrdinalIgnoreCase))
                    {
                        if (stream.TryGetProperty("codec_name", out var audioCodec))
                            result.AudioCodec = audioCodec.GetString() ?? string.Empty;
                    }

                    bool attachedPic = false;
                    if (stream.TryGetProperty("disposition", out var disposition) &&
                        disposition.TryGetProperty("attached_pic", out var attachedPicProp))
                    {
                        attachedPic = attachedPicProp.GetInt32() == 1;
                    }

                    if (attachedPic || codec.Equals("video", StringComparison.OrdinalIgnoreCase))
                    {
                        result.HasCover = true;
                        if (stream.TryGetProperty("width", out var widthProp) && widthProp.TryGetInt32(out var w))
                            result.CoverWidth = w;
                        if (stream.TryGetProperty("height", out var heightProp) && heightProp.TryGetInt32(out var h))
                            result.CoverHeight = h;
                        if (stream.TryGetProperty("codec_name", out var coverCodec))
                        {
                            var codecName = coverCodec.GetString() ?? string.Empty;
                            result.CoverType = codecName switch
                            {
                                "mjpeg" => "JPG",
                                "png" => "PNG",
                                "webp" => "WEBP",
                                _ => codecName.ToUpperInvariant()
                            };
                        }
                        result.CoverDimensions = result.CoverWidth > 0 && result.CoverHeight > 0 ? $"{result.CoverWidth}×{result.CoverHeight}" : Translator.GetString("NotAvailable", "غير متوفر");
                        if (result.CoverWidth > 0 && result.CoverHeight > 0)
                        {
                            result.CoverSize = string.Format(Translator.GetString("ApproxBytes", "{0} تقريباً"), FormatBytes((long)result.CoverWidth * result.CoverHeight / 8));
                        }
                    }
                }
            }

            return result;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] sizes = ["B", "KB", "MB", "GB"];
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }
            return $"{len:0.##} {sizes[order]}";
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
                throw new InvalidOperationException(errorBuilder.ToString().Trim());

            return outputBuilder.ToString();
        }

        private sealed class ProbeResult
        {
            public bool HasCover { get; set; }
            public int CoverWidth { get; set; }
            public int CoverHeight { get; set; }
            public string CoverDimensions { get; set; } = string.Empty;
            public string CoverType { get; set; } = string.Empty;
            public string CoverSize { get; set; } = string.Empty;
            public string AudioCodec { get; set; } = string.Empty;
            public int Bitrate { get; set; }
        }
    }
}
