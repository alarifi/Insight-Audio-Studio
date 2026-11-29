using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public class FfmpegService : IAudioProcessorService
    {
        private readonly string _toolsDir;
        private string _ffmpegPath;
        private string _ffprobePath;

        public FfmpegService(IStorageService storageService)
        {
            _toolsDir = storageService.GetToolsDirectory();
            _ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(_toolsDir, "ffmpeg.exe");
            _ffprobePath = SharedResourceResolver.ResolveFfmpegExecutable(_toolsDir, "ffprobe.exe");
        }

        private string GetFfmpegPath() => File.Exists(_ffmpegPath) ? _ffmpegPath : (_ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(_toolsDir, "ffmpeg.exe"));
        private string GetFfprobePath() => File.Exists(_ffprobePath) ? _ffprobePath : (_ffprobePath = SharedResourceResolver.ResolveFfmpegExecutable(_toolsDir, "ffprobe.exe"));

        public async Task<AudioStreamInfo> GetStreamInfoAsync(string filePath, CancellationToken cancellationToken = default)
        {
            var info = new AudioStreamInfo
            {
                FilePath = filePath,
                FileSizeBytes = File.Exists(filePath) ? new FileInfo(filePath).Length : 0,
                Format = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant(),
                SampleRate = 0,
                Channels = 0,
                Bitrate = 0,
                DurationSeconds = 0
            };

            if (!File.Exists(filePath))
                throw new FileNotFoundException("Input media file was not found.", filePath);

            string ffprobePath = GetFfprobePath();
            if (!File.Exists(ffprobePath))
                throw new FileNotFoundException("ffprobe executable was not found.", ffprobePath);

            try
            {
                var args = $"-v quiet -print_format json -show_format -show_streams \"{filePath}\"";
                var output = await RunProcessAsync(_ffprobePath, args, cancellationToken);
                using var doc = JsonDocument.Parse(output);
                var root = doc.RootElement;
                if (root.TryGetProperty("format", out var formatProp))
                {
                    if (formatProp.TryGetProperty("duration", out var durProp) && double.TryParse(durProp.GetString(), out var dur))
                    {
                        info.DurationSeconds = dur;
                    }
                    if (formatProp.TryGetProperty("bit_rate", out var brProp) && int.TryParse(brProp.GetString(), out var br))
                    {
                        info.Bitrate = br / 1000;
                    }
                }
                if (root.TryGetProperty("streams", out var streamsProp))
                {
                    JsonElement? audioStream = null;
                    foreach (JsonElement stream in streamsProp.EnumerateArray())
                    {
                        if (stream.TryGetProperty("codec_type", out var codecType) &&
                            string.Equals(codecType.GetString(), "audio", StringComparison.OrdinalIgnoreCase))
                        {
                            audioStream = stream;
                            break;
                        }
                    }

                    if (audioStream is JsonElement stream0)
                    {
                        if (stream0.TryGetProperty("sample_rate", out var srProp) &&
                            int.TryParse(srProp.GetString(), out var sr))
                        {
                            info.SampleRate = sr;
                        }

                        if (stream0.TryGetProperty("channels", out var chProp) &&
                            chProp.TryGetInt32(out var ch))
                        {
                            info.Channels = ch;
                        }
                    }
                }
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("ffprobe returned invalid JSON output.", ex);
            }

            return info;
        }

        public async Task<string> ExtractAudioAsync(string inputVideoPath, string outputWavPath, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputVideoPath)) throw new FileNotFoundException("Input video file not found", inputVideoPath);
            
            var args = $"-y -i \"{inputVideoPath}\" -vn -acodec pcm_s16le -ar 44100 -ac 2 \"{outputWavPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);
            
            if (!File.Exists(outputWavPath))
            {
                throw new Exception("FFmpeg failed to extract audio file.");
            }
            return outputWavPath;
        }

        public async Task<string> ConvertAudioAsync(string inputPath, string outputPath, string format, int bitrateKbps, int sampleRate, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input audio file not found", inputPath);

            string codecArg = format.ToLowerInvariant() switch
            {
                "mp3" => "-c:a libmp3lame",
                "flac" => "-c:a flac",
                "wav" => "-c:a pcm_s16le",
                "aac" => "-c:a aac",
                "ogg" => "-c:a libvorbis",
                _ => ""
            };

            var args = $"-y -i \"{inputPath}\" {codecArg} -b:a {bitrateKbps}k -ar {sampleRate} \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath))
            {
                throw new Exception("FFmpeg failed to convert audio file.");
            }
            return outputPath;
        }

        public async Task<string> CompressAudioAsync(string inputPath, string outputPath, int targetBitrateKbps, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input file not found", inputPath);

            var args = $"-y -i \"{inputPath}\" -b:a {targetBitrateKbps}k \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath))
            {
                throw new Exception("FFmpeg failed to compress audio file.");
            }
            return outputPath;
        }

        public async Task<string> TrimAudioAsync(string inputPath, string outputPath, TimeSpan start, TimeSpan end, string format, int bitrateKbps, bool fadeIn, bool fadeOut, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input file not found", inputPath);

            string codecArg = format.ToLowerInvariant() switch
            {
                "mp3" => "-c:a libmp3lame",
                "flac" => "-c:a flac",
                "wav" => "-c:a pcm_s16le",
                "aac" => "-c:a aac",
                "ogg" => "-c:a libvorbis",
                _ => ""
            };

            string af = "";
            if (fadeIn || fadeOut)
            {
                var filters = new System.Collections.Generic.List<string>();
                if (fadeIn) filters.Add("afade=t=in:ss=0:d=2");
                if (fadeOut)
                {
                    double duration = (end - start).TotalSeconds;
                    double fadeOutStart = Math.Max(0, duration - 2);
                    filters.Add($"afade=t=out:st={fadeOutStart}:d=2");
                }
                af = $"-af \"{string.Join(",", filters)}\"";
            }

            var args = $"-y -ss {start.TotalSeconds} -to {end.TotalSeconds} -i \"{inputPath}\" {codecArg} -b:a {bitrateKbps}k {af} \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath)) throw new Exception("FFmpeg failed to trim audio file.");
            return outputPath;
        }

        public async Task<string> ProcessAudioSegmentsAsync(
            string inputPath,
            string outputPath,
            IReadOnlyList<AudioSegment> segments,
            bool extractSegments,
            TimeSpan totalDuration,
            string format,
            int bitrateKbps,
            bool fadeIn,
            bool fadeOut,
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath))
                throw new FileNotFoundException("Input file not found", inputPath);
            if (segments == null || segments.Count == 0)
                throw new InvalidOperationException("At least one valid audio segment is required.");
            if (totalDuration <= TimeSpan.Zero)
                throw new InvalidOperationException("Audio duration is not available.");

            var ordered = segments
                .OrderBy(segment => segment.Start)
                .ToList();
            var intervals = extractSegments
                ? ordered
                : BuildComplementIntervals(ordered, totalDuration);

            if (intervals.Count == 0)
                throw new InvalidOperationException("The selected segments leave no audio to export.");

            string codecArg = format.ToLowerInvariant() switch
            {
                "mp3" => "-c:a libmp3lame",
                "flac" => "-c:a flac",
                "wav" => "-c:a pcm_s16le",
                "aac" => "-c:a aac",
                "ogg" => "-c:a libvorbis",
                "m4a" => "-c:a aac",
                "opus" => "-c:a libopus",
                _ => ""
            };

            var filter = new StringBuilder();
            for (int index = 0; index < intervals.Count; index++)
            {
                var segment = intervals[index];
                filter.Append($"[0:a]atrim=start={FormatSeconds(segment.Start)}:end={FormatSeconds(segment.End)},asetpts=PTS-STARTPTS");
                filter.Append($"[s{index}];");
            }

            for (int index = 0; index < intervals.Count; index++)
                filter.Append($"[s{index}]");
            filter.Append($"concat=n={intervals.Count}:v=0:a=1");

            TimeSpan outputDuration = intervals.Aggregate(TimeSpan.Zero, (sum, item) => sum + (item.End - item.Start));
            var postFilters = new List<string>();
            if (fadeIn)
                postFilters.Add("afade=t=in:ss=0:d=2");
            if (fadeOut)
            {
                double fadeOutStart = Math.Max(0, outputDuration.TotalSeconds - 2);
                postFilters.Add($"afade=t=out:st={FormatSeconds(fadeOutStart)}:d=2");
            }
            if (postFilters.Count > 0)
                filter.Append(",").Append(string.Join(",", postFilters));
            filter.Append("[outa]");

            var args = $"-y -i \"{inputPath}\" -filter_complex \"{filter}\" -map \"[outa]\" -map_metadata 0 {codecArg} -b:a {bitrateKbps}k \"{outputPath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath))
                throw new Exception("FFmpeg failed to process audio segments.");
            return outputPath;
        }

        private static List<AudioSegment> BuildComplementIntervals(IReadOnlyList<AudioSegment> selected, TimeSpan totalDuration)
        {
            var remaining = new List<AudioSegment>();
            TimeSpan cursor = TimeSpan.Zero;
            foreach (var segment in selected.OrderBy(item => item.Start))
            {
                if (segment.Start > cursor)
                    remaining.Add(new AudioSegment(cursor, segment.Start));
                if (segment.End > cursor)
                    cursor = segment.End;
            }

            if (cursor < totalDuration)
                remaining.Add(new AudioSegment(cursor, totalDuration));
            return remaining;
        }

        private static string FormatSeconds(TimeSpan value) => value.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        private static string FormatSeconds(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        public async Task<string> MergeAudioAsync(System.Collections.Generic.IEnumerable<string> inputPaths, string outputPath, string format, int bitrateKbps, bool normalize, CancellationToken cancellationToken = default)
        {
            var files = System.Linq.Enumerable.ToList(inputPaths);
            if (files.Count < 2) throw new InvalidOperationException("At least two files are required for merging.");

            string codecArg = format.ToLowerInvariant() switch
            {
                "mp3" => "-c:a libmp3lame",
                "flac" => "-c:a flac",
                "wav" => "-c:a pcm_s16le",
                "aac" => "-c:a aac",
                "ogg" => "-c:a libvorbis",
                _ => ""
            };

            var argsBuilder = new System.Text.StringBuilder();
            argsBuilder.Append("-y ");
            
            foreach(var file in files)
            {
                if (!File.Exists(file)) throw new FileNotFoundException("Input file not found for merging", file);
                argsBuilder.Append($"-i \"{file}\" ");
            }

            argsBuilder.Append("-filter_complex \"");
            for(int i=0; i < files.Count; i++)
            {
                argsBuilder.Append($"[{i}:a]");
            }
            argsBuilder.Append($"concat=n={files.Count}:v=0:a=1");
            
            if (normalize)
            {
                argsBuilder.Append(",loudnorm");
            }
            
            argsBuilder.Append("[outa]\" -map \"[outa]\" ");
            argsBuilder.Append($"{codecArg} -b:a {bitrateKbps}k \"{outputPath}\"");

            await RunProcessAsync(_ffmpegPath, argsBuilder.ToString(), cancellationToken);

            if (!File.Exists(outputPath)) throw new Exception("FFmpeg failed to merge audio files.");
            return outputPath;
        }

        public async Task<string> GenerateWaveformAsync(string inputPath, string outputImagePath, int width = 800, int height = 150, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input file not found", inputPath);
            
            var args = $"-y -i \"{inputPath}\" -filter_complex \"showwavespic=s={width}x{height}:colors=#00F2FE\" -frames:v 1 \"{outputImagePath}\"";
            await RunProcessAsync(_ffmpegPath, args, cancellationToken);
            
            if (!File.Exists(outputImagePath)) throw new Exception("FFmpeg failed to generate waveform image.");
            return outputImagePath;
        }
        public async Task EmbedVideoFrameAsCoverAsync(string videoPath, string audioPath, string timestamp, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(videoPath)) throw new FileNotFoundException("Input video file not found", videoPath);
            if (!File.Exists(audioPath)) throw new FileNotFoundException("Input audio file not found", audioPath);

            // Only attempt cover art on MP3, M4A, FLAC for best compatibility
            string ext = Path.GetExtension(audioPath).ToLowerInvariant();
            if (ext != ".mp3" && ext != ".m4a" && ext != ".flac")
            {
                return; // Silently skip for formats that don't well support cover art (like WAV)
            }

            string tempJpg = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
            string tempAudio = Path.Combine(Path.GetDirectoryName(audioPath) ?? "", Guid.NewGuid().ToString("N") + ext);

            try
            {
                // Step 1: Extract frame
                var extractArgs = $"-y -ss {timestamp} -i \"{videoPath}\" -vframes 1 -q:v 2 \"{tempJpg}\"";
                await RunProcessAsync(_ffmpegPath, extractArgs, cancellationToken);

                if (!File.Exists(tempJpg)) return; // Could not extract frame

                // Step 2: Embed frame
                string embedArgs;
                if (ext == ".mp3")
                {
                    embedArgs = $"-y -i \"{audioPath}\" -i \"{tempJpg}\" -map 0:a -map 1:v -c copy -id3v2_version 3 -metadata:s:v title=\"Album cover\" -metadata:s:v comment=\"Cover (front)\" \"{tempAudio}\"";
                }
                else
                {
                    embedArgs = $"-y -i \"{audioPath}\" -i \"{tempJpg}\" -map 0:a -map 1:v -c copy -disposition:v attached_pic \"{tempAudio}\"";
                }

                await RunProcessAsync(_ffmpegPath, embedArgs, cancellationToken);

                // Step 3: Replace original audio with the one containing cover art
                if (File.Exists(tempAudio))
                {
                    File.Delete(audioPath);
                    File.Move(tempAudio, audioPath);
                }
            }
            finally
            {
                if (File.Exists(tempJpg)) File.Delete(tempJpg);
                if (File.Exists(tempAudio)) File.Delete(tempAudio);
            }
        }

        public async Task<string> RepairAudioAsync(string inputPath, string outputPath, bool deepRepair, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(inputPath)) throw new FileNotFoundException("Input file not found", inputPath);

            string inputExt = Path.GetExtension(inputPath).ToLowerInvariant();
            string args;

            if (!deepRepair && inputExt == ".mp3")
            {
                // Quick repair: remux, ignoring errors, retaining original encoding
                args = $"-y -err_detect ignore_err -i \"{inputPath}\" -c copy -map 0:a:0 \"{outputPath}\"";
            }
            else
            {
                // Deep repair or format change: Re-encode as MP3 to fix bitstream issues
                args = $"-y -err_detect ignore_err -i \"{inputPath}\" -c:a libmp3lame -b:a 192k -map 0:a:0 \"{outputPath}\"";
            }

            await RunProcessAsync(_ffmpegPath, args, cancellationToken);

            if (!File.Exists(outputPath)) throw new Exception("FFmpeg failed to repair the audio file.");
            return outputPath;
        }

        private static async Task<string> RunProcessAsync(string exePath, string arguments, CancellationToken cancellationToken)
        {
            if (!File.Exists(exePath))
                throw new FileNotFoundException("Executable tool was not found.", exePath);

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

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await TerminateProcessAsync(process);
                throw;
            }

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"External tool failed with exit code {process.ExitCode}.{Environment.NewLine}" +
                    errorBuilder.ToString().Trim());
            }

            return outputBuilder.ToString();
        }

        private static async Task TerminateProcessAsync(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
                return;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                    }
                }
                catch (InvalidOperationException)
                {
                    return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    return;
                }
            }

            try
            {
                if (!process.HasExited)
                {
                    await process.WaitForExitAsync(CancellationToken.None);
                }
            }
            catch (InvalidOperationException)
            {
                // The process exited between the state check and the wait.
            }
        }
    }
}
