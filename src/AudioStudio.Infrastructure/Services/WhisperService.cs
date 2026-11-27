using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Enums;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public sealed class WhisperService
    {
        private readonly string _whisperDir;
        private readonly string _modelsDir;
        private readonly string _ffmpegPath;
        private readonly string _tempDir;

        public WhisperService(IStorageService storageService)
        {
            if (storageService is null) throw new ArgumentNullException(nameof(storageService));

            var toolsDir = storageService.GetToolsDirectory();
            _whisperDir = Path.Combine(toolsDir, "Whisper");
            _modelsDir = Path.Combine(_whisperDir, "models");
            _ffmpegPath = SharedResourceResolver.ResolveFfmpegExecutable(toolsDir, "ffmpeg.exe");
            _tempDir = storageService.GetTempDirectory();
        }

        public static string GetModelFileName(AIModelType modelType) => modelType switch
        {
            AIModelType.WhisperMedium => "ggml-medium.bin",
            AIModelType.WhisperLarge => "ggml-large-v3-q8_0.bin",
            _ => "ggml-base.bin"
        };

        public static (string FileName, string DownloadUrl, string ApproxSize) GetModelDownloadSpec(AIModelType modelType) => modelType switch
        {
            AIModelType.WhisperMedium => (
                "ggml-medium.bin",
                "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-medium.bin",
                "1.43 GB"
            ),
            AIModelType.WhisperLarge => (
                "ggml-large-v3-q8_0.bin",
                "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-q8_0.bin",
                "1.54 GB"
            ),
            _ => (
                "ggml-base.bin",
                "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin",
                "141 MB"
            )
        };

        public static bool IsModelInstalled(AIModelType modelType, string toolsDirectory)
        {
            string fileName = GetModelFileName(modelType);
            string localDir = Path.Combine(toolsDirectory, "Whisper", "models");
            string resolvedPath = SharedResourceResolver.ResolveWhisperModel(fileName, localDir);
            return File.Exists(resolvedPath);
        }

        public static async Task<string> DownloadModelAsync(
            AIModelType modelType,
            string toolsDirectory,
            IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var (fileName, url, _) = GetModelDownloadSpec(modelType);
            string targetDir = SharedResourceResolver.GetWhisperModelsTargetDirectory(toolsDirectory);
            string finalPath = Path.Combine(targetDir, fileName);
            string tempPath = finalPath + ".downloading";

            using var httpClient = new HttpClient { Timeout = TimeSpan.FromHours(4) };
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? -1L;
            long downloadedBytes = 0L;

            try
            {
                await using (var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                    {
                        await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        downloadedBytes += read;
                        double percent = totalBytes > 0 ? (double)downloadedBytes * 100.0 / totalBytes : 0.0;
                        progress?.Report((percent, downloadedBytes, totalBytes));
                    }
                }

                if (File.Exists(finalPath))
                    File.Delete(finalPath);
                File.Move(tempPath, finalPath);
                return finalPath;
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
                throw;
            }
        }

        public async Task<TranscriptionResult> TranscribeAsync(
            string inputWavPath,
            AIModelType modelType,
            Language language,
            string outputSrtPath,
            Action<int>? progressCallback = null,
            CancellationToken cancellationToken = default,
            TranscriptionTask task = TranscriptionTask.TranscribeOriginal,
            ProcessingDevice device = ProcessingDevice.Auto,
            bool exportSrt = true,
            bool exportVtt = true,
            bool exportTxt = false,
            bool exportJson = false,
            bool exportLrc = false,
            Action<string>? statusCallback = null)
        {
            if (!File.Exists(inputWavPath))
                throw new FileNotFoundException("ملف الصوت المطلوب تفريغه غير موجود.", inputWavPath);

            string whisperExePath = ResolveWhisperExecutable();
            string modelPath = ResolveModelPath(modelType);

            if (!File.Exists(_ffmpegPath))
                throw new FileNotFoundException("لم يتم العثور على ffmpeg.exe.", _ffmpegPath);

            Directory.CreateDirectory(_tempDir);
            Directory.CreateDirectory(Path.GetDirectoryName(outputSrtPath) ?? _tempDir);

            progressCallback?.Invoke(10);

            string langCode = ToWhisperLanguageCode(language);
            string temp16kPath = Path.Combine(_tempDir, $"whisper_16k_{Guid.NewGuid():N}.wav");
            string tempOutPrefix = Path.Combine(_tempDir, $"whisper_out_{Guid.NewGuid():N}");

            try
            {
                PerformanceProfiler.Start("Whisper Input Prep");
                await ConvertToWhisperWavAsync(inputWavPath, temp16kPath, cancellationToken);
                PerformanceProfiler.Stop("Whisper Input Prep");
                progressCallback?.Invoke(30);

                var args = new StringBuilder();
                args.Append($"-m \"{modelPath}\" ");
                args.Append($"-f \"{temp16kPath}\" ");
                args.Append($"-of \"{tempOutPrefix}\" ");
                args.Append("-osrt -ovtt -otxt -oj -olrc ");
                args.Append($"-l {langCode} ");
                args.Append($"-t {GetSafeThreadCount()} ");

                if (task == TranscriptionTask.Translate)
                {
                    args.Append("-tr ");
                }

                IDictionary<string, string?>? envVars = null;
                bool attemptCuda = false;

                if (device == ProcessingDevice.Cpu)
                {
                    args.Append("-ng ");
                    statusCallback?.Invoke("⚡ التعرف الصوتي بالذكاء الاصطناعي (المعالج)...");
                    PerformanceProfiler.IsWhisperCuda = false;
                    PerformanceProfiler.WhisperRequestedDevice = "CPU";
                    PerformanceProfiler.WhisperAttemptedBackend = "CPU (-ng)";
                    PerformanceProfiler.WhisperActualBackend = "CPU";
                    PerformanceProfiler.WhisperFallbackOccurred = false;
                    PerformanceProfiler.WhisperFallbackReason = "تم الاختيار يدويًا للمعالج المركزي";
                }
                else if (device == ProcessingDevice.NvidiaGpu || device == ProcessingDevice.Auto)
                {
                    attemptCuda = true;
                    string? sharedWhisper = SharedResourceResolver.ResolveWhisperSharedDirectory();
                    string cuda11Dir = Path.Combine(_whisperDir, "CUDA11");
                    string isolatedPath = (sharedWhisper != null ? sharedWhisper + ";" : "") +
                                         cuda11Dir + ";" + _whisperDir + ";" +
                                         (Environment.GetEnvironmentVariable("PATH") ?? "");
                    envVars = new Dictionary<string, string?>
                    {
                        ["CUDA_VISIBLE_DEVICES"] = "0",
                        ["PATH"] = isolatedPath
                    };

                    PerformanceProfiler.WhisperRequestedDevice = device == ProcessingDevice.NvidiaGpu ? "NVIDIA GPU" : "Auto";
                    PerformanceProfiler.WhisperAttemptedBackend = "CUDA";
                    statusCallback?.Invoke("⚡ جارٍ تهيئة التعرف الصوتي بالذكاء الاصطناعي...");
                }

                PerformanceProfiler.Start("Whisper Process");
                ProcessResult result = await RunProcessAsync(
                    whisperExePath,
                    args.ToString(),
                    _whisperDir,
                    progressCallback,
                    cancellationToken,
                    envVars);
                PerformanceProfiler.Stop("Whisper Process");

                string combinedOutput = result.StandardOutput + "\n" + result.StandardError;
                bool isCudaUsed = attemptCuda && result.ExitCode == 0 &&
                                  !combinedOutput.Contains("no GPU found") &&
                                  !combinedOutput.Contains("failed to find ggml_backend_init") &&
                                  !combinedOutput.Contains("BLAS (type: 3)") &&
                                  (combinedOutput.Contains("CUDA") || combinedOutput.Contains("gpu_device = 0"));

                if (attemptCuda)
                {
                    if (isCudaUsed)
                    {
                        PerformanceProfiler.IsWhisperCuda = true;
                        PerformanceProfiler.WhisperActualBackend = "CUDA";
                        PerformanceProfiler.WhisperFallbackOccurred = false;
                        PerformanceProfiler.WhisperFallbackReason = "لا يوجد";
                        statusCallback?.Invoke("⚡ التعرف الصوتي بالذكاء الاصطناعي (تسريع NVIDIA)...");
                    }
                    else
                    {
                        string reason = combinedOutput.Contains("failed to find ggml_backend_init") || combinedOutput.Contains("no GPU found")
                            ? "عدم توافق رموز ggml-cuda.dll مع محمل ggml.dll أو عدم العثور على GPU (مطلوب ggml_backend_init)"
                            : "تعذر تشغيل أو تفعيل CUDA";

                        if (device == ProcessingDevice.NvidiaGpu)
                        {
                            PerformanceProfiler.WhisperActualBackend = "Failed (No Silent Fallback)";
                            PerformanceProfiler.WhisperFallbackOccurred = false;
                            PerformanceProfiler.WhisperFallbackReason = reason;
                            statusCallback?.Invoke("⚠️ تعذر تشغيل التعرف الصوتي باستخدام بطاقة NVIDIA؛ تم إيقاف المرحلة وفق الإعداد اليدوي دون تراجع صامت.");
                            throw new InvalidOperationException(
                                "تعذر تشغيل Whisper باستخدام بطاقة NVIDIA دون تراجع (No Silent Fallback).\n" +
                                $"السبب الفني: {reason}\n" +
                                $"تفاصيل المخرجات:\n{result.StandardOutput}\n{result.StandardError}");
                        }
                        else // Auto
                        {
                            Debug.WriteLine($"[WHISPER AUTO FALLBACK] CUDA check failed ({reason}). Retrying once with -ng...");
                            PerformanceProfiler.WhisperFallbackOccurred = true;
                            PerformanceProfiler.WhisperFallbackReason = reason;
                            statusCallback?.Invoke("⚡ التعرف الصوتي بالذكاء الاصطناعي (المعالج)...");

                            args.Append("-ng ");
                            PerformanceProfiler.Start("Whisper Process");
                            result = await RunProcessAsync(
                                whisperExePath,
                                args.ToString(),
                                _whisperDir,
                                progressCallback,
                                cancellationToken,
                                null);
                            PerformanceProfiler.Stop("Whisper Process");

                            PerformanceProfiler.IsWhisperCuda = false;
                            PerformanceProfiler.WhisperActualBackend = "CPU";
                        }
                    }
                }
                else
                {
                    PerformanceProfiler.IsWhisperCuda = false;
                }

                if (result.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        "فشل محرك Whisper.\n" +
                        $"Exit code: {result.ExitCode}\n" +
                        result.StandardError.Trim());
                }

                progressCallback?.Invoke(90);

                PerformanceProfiler.Start("Subtitle Export");
                string tempSrt = tempOutPrefix + ".srt";
                string tempVtt = tempOutPrefix + ".vtt";
                string tempTxt = tempOutPrefix + ".txt";
                string tempJson = tempOutPrefix + ".json";
                string tempLrc = tempOutPrefix + ".lrc";

                if (!File.Exists(tempSrt))
                {
                    throw new InvalidOperationException(
                        "انتهى Whisper دون إنشاء ملف SRT.\n" +
                        result.StandardError.Trim());
                }

                File.Copy(tempSrt, outputSrtPath, true);

                string vttPath = Path.ChangeExtension(outputSrtPath, ".vtt");
                string txtPath = Path.ChangeExtension(outputSrtPath, ".txt");
                string jsonPath = Path.ChangeExtension(outputSrtPath, ".json");
                string lrcPath = Path.ChangeExtension(outputSrtPath, ".lrc");

                if (File.Exists(tempVtt)) File.Copy(tempVtt, vttPath, true);
                if (File.Exists(tempTxt)) File.Copy(tempTxt, txtPath, true);
                if (File.Exists(tempJson)) File.Copy(tempJson, jsonPath, true);
                if (File.Exists(tempLrc)) File.Copy(tempLrc, lrcPath, true);
                PerformanceProfiler.Stop("Subtitle Export");

                var transcription = new TranscriptionResult
                {
                    OutputSrtPath = outputSrtPath,
                    OutputVttPath = exportVtt ? vttPath : string.Empty,
                    OutputTxtPath = exportTxt ? txtPath : string.Empty,
                    OutputJsonPath = exportJson ? jsonPath : string.Empty,

                    OutputLrcPath = exportLrc ? lrcPath : string.Empty,
                    SrtContent = await File.ReadAllTextAsync(outputSrtPath, cancellationToken),
                    ProcessingDurationSeconds = result.Duration.TotalSeconds
                };

                transcription.FullText = ParseTextFromSrt(transcription.SrtContent);
                if (File.Exists(vttPath))
                    transcription.VttContent = await File.ReadAllTextAsync(vttPath, cancellationToken);
                if (File.Exists(txtPath))
                    transcription.TxtContent = await File.ReadAllTextAsync(txtPath, cancellationToken);
                if (File.Exists(jsonPath))
                    transcription.JsonContent = await File.ReadAllTextAsync(jsonPath, cancellationToken);
                if (File.Exists(lrcPath))
                    transcription.LrcContent = await File.ReadAllTextAsync(lrcPath, cancellationToken);

                // تنظيف الملفات غير المحددة للتصدير في المجلد النهائي إذا رغب المستخدم

                if (!exportVtt && File.Exists(vttPath)) File.Delete(vttPath);
                if (!exportTxt && File.Exists(txtPath)) File.Delete(txtPath);
                if (!exportJson && File.Exists(jsonPath)) File.Delete(jsonPath);
                if (!exportLrc && File.Exists(lrcPath)) File.Delete(lrcPath);

                progressCallback?.Invoke(100);
                return transcription;
            }
            finally
            {
                DeleteIfExists(temp16kPath);
                DeleteIfExists(tempOutPrefix + ".srt");
                DeleteIfExists(tempOutPrefix + ".vtt");
                DeleteIfExists(tempOutPrefix + ".txt");
                DeleteIfExists(tempOutPrefix + ".json");
                DeleteIfExists(tempOutPrefix + ".lrc");
            }
        }

        private string ResolveWhisperExecutable()
        {
            string? sharedWhisper = SharedResourceResolver.ResolveWhisperSharedDirectory();

            string[] candidates =
            {
                Path.Combine(_whisperDir, "whisper-cli.exe"),
                Path.Combine(_whisperDir, "whisper.cpp.exe"),
                Path.Combine(_whisperDir, "main.exe"),
                sharedWhisper != null ? Path.Combine(sharedWhisper, "whisper-cli.exe") : string.Empty,
                sharedWhisper != null ? Path.Combine(sharedWhisper, "whisper.cpp.exe") : string.Empty,
                sharedWhisper != null ? Path.Combine(sharedWhisper, "main.exe") : string.Empty
            };

            string? executable = candidates.Where(s => !string.IsNullOrEmpty(s)).FirstOrDefault(File.Exists);
            if (executable is null)
            {
                throw new FileNotFoundException("لم يتم العثور على محرك Whisper التنفيذي داخل tools\\Whisper أو المجلد المشترك.");
            }

            return executable;
        }

        private string ResolveModelPath(AIModelType modelType)
        {
            string fileName = GetModelFileName(modelType);

            string modelPath = SharedResourceResolver.ResolveWhisperModel(fileName, _modelsDir);
            if (!File.Exists(modelPath))
            {
                throw new FileNotFoundException(
                    $"نموذج Whisper المحدد غير موجود: {fileName}",
                    modelPath);
            }

            return modelPath;
        }

        private async Task ConvertToWhisperWavAsync(
            string inputPath,
            string outputPath,
            CancellationToken cancellationToken)
        {
            string arguments =
                $"-y -hide_banner -loglevel error -i \"{inputPath}\" " +
                $"-vn -ar 16000 -ac 1 -c:a pcm_s16le \"{outputPath}\"";

            ProcessResult result = await RunProcessAsync(
                _ffmpegPath,
                arguments,
                Path.GetDirectoryName(_ffmpegPath) ?? Environment.CurrentDirectory,
                null,
                cancellationToken);

            if (result.ExitCode != 0 || !File.Exists(outputPath))
            {
                throw new InvalidOperationException(
                    "فشل تحويل الملف إلى WAV 16 kHz المطلوب لـ Whisper.\n" +
                    result.StandardError.Trim());
            }

            if (PerformanceProfiler.AudioDurationSeconds <= 0 && File.Exists(outputPath))
            {
                PerformanceProfiler.AudioDurationSeconds = new FileInfo(outputPath).Length / 32000.0;
            }
        }

        private static async Task<ProcessResult> RunProcessAsync(
            string fileName,
            string arguments,
            string workingDirectory,
            Action<int>? progressCallback,
            CancellationToken cancellationToken,
            IDictionary<string, string?>? environmentVariables = null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            if (environmentVariables != null)
            {
                foreach (var kvp in environmentVariables)
                {
                    psi.EnvironmentVariables[kvp.Key] = kvp.Value;
                }
            }

            using var process = new Process { StartInfo = psi };
            var stopwatch = Stopwatch.StartNew();
            process.Start();

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            while (!process.HasExited)
            {
                await Task.Delay(500, cancellationToken);
                if (progressCallback != null)
                {
                    int progress = 35 + (int)Math.Min(50, stopwatch.Elapsed.TotalSeconds * 0.7);
                    progressCallback(progress);
                }
            }

            await process.WaitForExitAsync(cancellationToken);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;
            stopwatch.Stop();

            return new ProcessResult(process.ExitCode, stdout, stderr, stopwatch.Elapsed);
        }

        private static int GetSafeThreadCount()
        {
            int available = Math.Max(1, Environment.ProcessorCount - 1);
            return Math.Min(available, 16);
        }

        private static string ToWhisperLanguageCode(Language language) => language switch
        {
            Language.Arabic => "ar",
            Language.English => "en",
            Language.Spanish => "es",
            Language.French => "fr",
            Language.German => "de",
            Language.Italian => "it",
            Language.Portuguese => "pt",
            Language.Russian => "ru",
            Language.Turkish => "tr",
            Language.Dutch => "nl",
            Language.Polish => "pl",
            Language.Chinese => "zh",
            Language.Japanese => "ja",
            Language.Korean => "ko",
            Language.Hindi => "hi",
            _ => "auto"
        };

        private static string ParseTextFromSrt(string srt)
        {
            string[] lines = srt.Split(
                new[] { "\r\n", "\r", "\n" },
                StringSplitOptions.RemoveEmptyEntries);

            var builder = new StringBuilder();
            foreach (string line in lines)
            {
                if (int.TryParse(line, out _) || line.Contains("-->")) continue;
                builder.Append(line).Append(' ');
            }

            return builder.ToString().Trim();
        }

        private static void DeleteIfExists(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private sealed record ProcessResult(
            int ExitCode,
            string StandardOutput,
            string StandardError,
            TimeSpan Duration);
    }
}
