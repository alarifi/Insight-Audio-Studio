using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Enums;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Infrastructure.Audio.MDX;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace AudioStudio.Infrastructure.Services
{
    /// <summary>
    /// خدمة فصل الأصوات عن الموسيقى باستخدام نموذج Kim Vocal 2 بصيغة MDX الطيفية الحقيقية.
    /// تنفذ STFT، معالجة ONNX بالدفعات المتراكبة، و iSTFT مع التراكب والتطبيع.
    /// </summary>
    public sealed class OnnxVocalSeparatorService : IVocalSeparatorService
    {
        private readonly IStorageService _storageService;

        public OnnxVocalSeparatorService(
            IStorageService storageService,
            IAudioProcessorService audioProcessor)
        {
            _storageService = storageService ?? throw new ArgumentNullException(nameof(storageService));
            _ = audioProcessor ?? throw new ArgumentNullException(nameof(audioProcessor));
        }

        public static bool IsModelInstalled(string toolsDirectory)
        {
            string defaultLocalPath = Path.Combine(toolsDirectory, "Kim_Vocal_2.onnx");
            return File.Exists(SharedResourceResolver.ResolveKimVocalModel(defaultLocalPath));
        }

        private string ResolveOnnxModelPath()
        {
            string defaultLocalPath = Path.Combine(_storageService.GetToolsDirectory(), "Kim_Vocal_2.onnx");
            return SharedResourceResolver.ResolveKimVocalModel(defaultLocalPath);
        }

        public async Task<(string cleanVoicePath, string isolatedMusicPath)> SeparateVocalsAsync(
            string inputWavPath,
            string outputDirectory,
            string baseFileName,
            Action<int>? progressCallback = null,
            CancellationToken cancellationToken = default,
            ProcessingDevice device = ProcessingDevice.Auto)
        {
            if (!File.Exists(inputWavPath))
                throw new FileNotFoundException("ملف WAV المطلوب فصله غير موجود.", inputWavPath);

            string onnxModelPath = ResolveOnnxModelPath();
            if (!File.Exists(onnxModelPath))
                throw new FileNotFoundException("نموذج Kim_Vocal_2.onnx غير موجود.", onnxModelPath);

            Directory.CreateDirectory(outputDirectory);
            progressCallback?.Invoke(5);

            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 1. تحميل إعدادات نموذج MDX ديناميكيًا من ملف mdx_model_data.json
                var config = MdxModelConfig.Load(onnxModelPath, _storageService.GetToolsDirectory());
                progressCallback?.Invoke(10);

                // 2. قراءة صوت الإدخال WAV بصيغة Stereo float PCM
                PerformanceProfiler.Start("PCM Loading");
                var (origLeft, origRight, sampleRate) = WavAudioIo.ReadWavStereo(inputWavPath);
                int originalSampleCount = origLeft.Length;
                PerformanceProfiler.Stop("PCM Loading");
                PerformanceProfiler.AudioDurationSeconds = sampleRate > 0 ? (double)originalSampleCount / sampleRate : 0.0;
                progressCallback?.Invoke(20);

                // 3. حساب STFT للطيف المتردد
                PerformanceProfiler.Start("MDX STFT");
                var stftProcessor = new MdxStftProcessor(config);
                var inputSpectrogram = stftProcessor.ComputeStft(origLeft, origRight);
                PerformanceProfiler.Stop("MDX STFT");
                progressCallback?.Invoke(30);

                // 4. إعداد جلسة ONNX Runtime بحسب جهاز المعالجة المطلوب (Auto / CPU / CUDA) عبر OnnxSessionFactory
                var availProviders = OrtEnv.Instance().GetAvailableProviders();
                Debug.WriteLine($"[ONNX TEST] Available Providers Before Session: {string.Join(", ", availProviders)}");
                using var session = OnnxSessionFactory.CreateSession(onnxModelPath, device);
                Debug.WriteLine($"[ONNX TEST] Session Created successfully for device: {device}");
                PerformanceProfiler.IsOrtSessionReused = true;
                string inputName = session.InputMetadata.Keys.First();

                int dimT = config.DimT;
                int chunkStep = Math.Max(1, dimT / 2); // 50% overlap
                int totalFrames = inputSpectrogram.TotalFrames;
                int totalChunks = Math.Max(1, (totalFrames + chunkStep - 1) / chunkStep);

                var accumSpec = new MdxSpectrogram(config.DimF, totalFrames);
                float[] frameWeights = new float[totalFrames];
                var istftProcessor = new MdxIstftProcessor(config);

                double totalPrepTime = 0.0;
                double totalInferTime = 0.0;
                double totalAccumTime = 0.0;

                // 5. معالجة شرائح الطيف المتراكبة من خلال نموذج ONNX
                for (int c = 0; c < totalChunks; c++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    int startFrame = c * chunkStep;
                    if (startFrame >= totalFrames) break;

                    var swPrep = Stopwatch.StartNew();
                    float[] inputFloats = stftProcessor.PrepareInputTensor(inputSpectrogram, startFrame, dimT);
                    var tensor = new DenseTensor<float>(inputFloats, new[] { 1, 4, config.DimF, dimT });
                    swPrep.Stop();
                    totalPrepTime += swPrep.Elapsed.TotalSeconds;

                    var swInfer = Stopwatch.StartNew();
                    using var results = session.Run(new[] { NamedOnnxValue.CreateFromTensor(inputName, tensor) });
                    var outputTensor = results.First().AsTensor<float>();
                    swInfer.Stop();
                    totalInferTime += swInfer.Elapsed.TotalSeconds;

                    var swAccum = Stopwatch.StartNew();
                    istftProcessor.AccumulateChunk(
                        accumSpec,
                        frameWeights,
                        outputTensor.ToArray(),
                        startFrame,
                        dimT);
                    swAccum.Stop();
                    totalAccumTime += swAccum.Elapsed.TotalSeconds;

                    int pct = 30 + (int)(50.0 * (c + 1) / totalChunks);
                    progressCallback?.Invoke(Math.Min(80, pct));
                }

                PerformanceProfiler.Record("Tensor Preparation", totalPrepTime);
                PerformanceProfiler.Record("ONNX Inference", totalInferTime);
                PerformanceProfiler.Record("Overlap Add", totalAccumTime);

                // 6. إعادة بناء صوت الغناء Vocals (iSTFT)
                progressCallback?.Invoke(85);
                PerformanceProfiler.Start("MDX iSTFT");
                var (vocalsLeft, vocalsRight) = istftProcessor.Reconstruct(accumSpec, frameWeights, originalSampleCount);

                // 7. حساب الموسيقى Instrumental بالطرح (Original - Vocals)
                float[] instLeft = new float[originalSampleCount];
                float[] instRight = new float[originalSampleCount];

                for (int i = 0; i < originalSampleCount; i++)
                {
                    instLeft[i] = origLeft[i] - vocalsLeft[i];
                    instRight[i] = origRight[i] - vocalsRight[i];
                }
                PerformanceProfiler.Stop("MDX iSTFT");

                progressCallback?.Invoke(92);

                PerformanceProfiler.Start("WAV Export");
                string cleanVoicePath = Path.Combine(outputDirectory, $"{baseFileName}_Vocals.wav");
                string isolatedMusicPath = Path.Combine(outputDirectory, $"{baseFileName}_Instrumental.wav");

                WavAudioIo.WriteWavStereo16Bit(cleanVoicePath, vocalsLeft, vocalsRight, sampleRate);
                WavAudioIo.WriteWavStereo16Bit(isolatedMusicPath, instLeft, instRight, sampleRate);
                PerformanceProfiler.Stop("WAV Export");

                progressCallback?.Invoke(100);
                return (cleanVoicePath, isolatedMusicPath);
            }, cancellationToken);
        }
    }
}
