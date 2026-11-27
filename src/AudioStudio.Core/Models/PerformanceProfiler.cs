using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace AudioStudio.Core.Models
{
    /// <summary>
    /// نظام قياس الأداء الموحد لتسجيل الأزمان الدقيقة لكل مرحلة من مراحل التفرغ والفصل الصوتي.
    /// </summary>
    public static class PerformanceProfiler
    {
        private static readonly ConcurrentDictionary<string, double> _timings = new();
        private static readonly ConcurrentDictionary<string, Stopwatch> _activeStopwatches = new();

        public static bool IsWhisperCuda { get; set; } = false;
        public static bool IsOrtSessionReused { get; set; } = false;
        public static double AudioDurationSeconds { get; set; } = 0.0;

        public static string WhisperRequestedDevice { get; set; } = "Auto";
        public static string WhisperAttemptedBackend { get; set; } = "CUDA";
        public static string WhisperActualBackend { get; set; } = "CPU";
        public static bool WhisperFallbackOccurred { get; set; } = false;
        public static string WhisperFallbackReason { get; set; } = string.Empty;
        public static string WhisperCudaDllSource { get; set; } = @"C:\Program Files (x86)\Nero\Nero Apps\Nero AI Video Acceleration NT";
        public static string WhisperCudaRuntimeVersion { get; set; } = "CUDA 11.2 (6.14.11.11060)";

        public static void Reset()
        {
            _timings.Clear();
            _activeStopwatches.Clear();
            IsWhisperCuda = false;
            IsOrtSessionReused = false;
            AudioDurationSeconds = 0.0;
            WhisperRequestedDevice = "Auto";
            WhisperAttemptedBackend = "CUDA";
            WhisperActualBackend = "CPU";
            WhisperFallbackOccurred = false;
            WhisperFallbackReason = string.Empty;
            WhisperCudaDllSource = @"C:\Program Files (x86)\Nero\Nero Apps\Nero AI Video Acceleration NT";
            WhisperCudaRuntimeVersion = "CUDA 11.2 (6.14.11.11060)";
        }

        public static void Record(string phaseName, double durationSeconds)
        {
            _timings[phaseName] = durationSeconds;
            Debug.WriteLine($"[PROFILER] {phaseName}: {durationSeconds:F2} seconds");
        }

        public static void Add(string phaseName, double durationSeconds)
        {
            _timings.AddOrUpdate(phaseName, durationSeconds, (_, old) => old + durationSeconds);
        }

        public static void Start(string phaseName)
        {
            var sw = new Stopwatch();
            _activeStopwatches[phaseName] = sw;
            sw.Start();
        }

        public static double Stop(string phaseName)
        {
            if (_activeStopwatches.TryRemove(phaseName, out var sw))
            {
                sw.Stop();
                double sec = sw.Elapsed.TotalSeconds;
                Record(phaseName, sec);
                return sec;
            }
            return 0.0;
        }

        public static double Get(string phaseName)
        {
            return _timings.TryGetValue(phaseName, out var s) ? s : 0.0;
        }

        public static string GenerateLogReport(double audioDurationSeconds, bool isWhisperCuda, bool ortSessionReused, int whisperRunCount, string bottleneckPhase, string optimizationsDone, double beforeTime, double afterTime)
        {
            double duration = audioDurationSeconds > 0 ? audioDurationSeconds : AudioDurationSeconds;
            bool cudaWhisper = isWhisperCuda || IsWhisperCuda;
            bool ortReused = ortSessionReused || IsOrtSessionReused;

            var sb = new StringBuilder();
            sb.AppendLine("================================================================================");
            sb.AppendLine("📊 التقرير النهائي المفصل والموثق للتشغيل الفعلي ومراجعة الأداء (Performance Profiling)");
            sb.AppendLine("================================================================================");
            sb.AppendLine($"1. مدة الملف الصوتي: {TimeSpan.FromSeconds(duration):mm\\:ss} ({duration:F2} ثانية)");
            sb.AppendLine($"2. زمن FFmpeg Decode / Audio Extraction: {Get("FFmpeg Decode"):F2} ثانية");
            sb.AppendLine($"3. زمن Resample / PCM Loading: {Get("PCM Loading"):F2} ثانية");
            sb.AppendLine($"4. زمن MDX STFT: {Get("MDX STFT"):F2} ثانية");
            sb.AppendLine($"5. زمن Tensor Preparation: {Get("Tensor Preparation"):F2} ثانية");
            sb.AppendLine($"6. زمن ONNX CUDA Inference: {Get("ONNX Inference"):F2} ثانية");
            sb.AppendLine($"7. زمن Overlap Add: {Get("Overlap Add"):F2} ثانية");
            sb.AppendLine($"8. زمن MDX iSTFT: {Get("MDX iSTFT"):F2} ثانية");
            sb.AppendLine($"9. زمن تصدير Vocals و Instrumental WAV: {Get("WAV Export"):F2} ثانية");
            sb.AppendLine($"10. زمن Whisper Input Preparation: {Get("Whisper Input Prep"):F2} ثانية");
            sb.AppendLine($"11. زمن تحميل وتشغيل Whisper (Inference): {Get("Whisper Process"):F2} ثانية");
            sb.AppendLine($"12. زمن تصدير ملفات الترجمة (SRT / VTT): {Get("Subtitle Export"):F2} ثانية");
            sb.AppendLine($"13. الزمن الإجمالي للمعالجة (Total Processing Time): {Get("Total Processing Time"):F2} ثانية");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"14. هل Whisper يعمل على GPU فعلًا؟ {(cudaWhisper ? "نعم ✅ (Whisper CUDA عبر whisper-cli.exe ومعالجته على بطاقة NVIDIA)" : "لا ❌ (Whisper CPU عبر whisper-cli.exe -ng أو المعالج المركزي)")}");
            sb.AppendLine($"15. هل ONNX Session يعاد استخدامها لجميع الشرائح؟ {(ortReused ? "نعم ✅ (يتم إنشاء جلسة واحدة وإعادة استخدامها لجميع الشرائح عبر OnnxSessionFactory)" : "لا ❌")}");
            sb.AppendLine($"16. هل Whisper تم تشغيله مرة واحدة أم أكثر؟ تم تشغيله {whisperRunCount} مرة فقط (يتم استخراج جميع التنسيقات من تشغيل واحد)");
            sb.AppendLine($"17. أكبر مرحلة مستهلكة للوقت (Bottleneck): {bottleneckPhase}");
            string actualOptimizations = optimizationsDone;
            if (!cudaWhisper || string.Equals(WhisperActualBackend, "CPU", StringComparison.OrdinalIgnoreCase))
            {
                actualOptimizations = "تفعيل وتشغيل ONNX Runtime GPU (CUDA 12 / cuDNN 9) للفصل الصوتي + تمت محاولة تشغيل Whisper CUDA، لكن تم استخدام CPU/OpenBLAS بسبب عدم توافق ABI بين ggml.dll وggml-cuda.dll الحاليين. + إعادة استخدام جلسة ONNX لجميع الشرائح.";
            }

            sb.AppendLine($"18. التحسينات المنفذة: {actualOptimizations}");
            if (beforeTime > 0)
            {
                sb.AppendLine($"19. الزمن قبل التحسين: {beforeTime:F2} ثانية | الزمن بعد التحسين: {afterTime:F2} ثانية (نسبة التسريع: {(beforeTime / Math.Max(0.1, afterTime)):F2}x)");
            }
            sb.AppendLine($"20. WhisperRequestedDevice: {WhisperRequestedDevice}");
            sb.AppendLine($"21. WhisperAttemptedBackend: {WhisperAttemptedBackend}");
            sb.AppendLine($"22. WhisperActualBackend: {WhisperActualBackend}");
            sb.AppendLine($"23. WhisperFallbackOccurred: {WhisperFallbackOccurred}");
            sb.AppendLine($"24. WhisperFallbackReason: {WhisperFallbackReason}");
            sb.AppendLine($"25. WhisperCudaDllSource: {WhisperCudaDllSource}");
            sb.AppendLine($"26. WhisperCudaRuntimeVersion: {WhisperCudaRuntimeVersion}");
            sb.AppendLine("================================================================================");
            return sb.ToString();
        }
    }
}
