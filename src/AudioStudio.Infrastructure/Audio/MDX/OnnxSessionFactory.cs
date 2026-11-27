using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using AudioStudio.Core.Enums;
using Microsoft.ML.OnnxRuntime;

namespace AudioStudio.Infrastructure.Audio.MDX
{
    /// <summary>
    /// مصنع إنشاء جلسات ONNX Runtime (InferenceSession) مع دعم أجهزة المعالجة المختلفة:
    /// - Auto: محاولة التفعيل على NVIDIA CUDA أولاً مع التراجع التلقائي إلى المعالج CPU
    /// - CPU: تشغيل مباشر على المعالج المركزي
    /// - NVIDIA CUDA: تفعيل تسريع بطاقة الرسوميات عبر AppendExecutionProvider_CUDA
    /// </summary>
    public static class OnnxSessionFactory
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        private static bool _pathsConfigured = false;

        private static void EnsureNativeDllPaths()
        {
            if (_pathsConfigured) return;
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string toolsDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "tools"));
                if (!Directory.Exists(toolsDir))
                    toolsDir = Path.Combine(baseDir, "tools");

                string whisperDir = Path.Combine(toolsDir, "Whisper");
                string cuda12Dir = Path.Combine(toolsDir, "CUDA12");
                string cudnn9Dir = Path.Combine(toolsDir, "cuDNN9");
                string runtimesDir = Path.Combine(baseDir, "runtimes", "win-x64", "native");
                
                string? sharedAiRoot = Services.SharedResourceResolver.GetSharedAiModelsRoot();
                string sharedCuda11 = sharedAiRoot != null 
                    ? Path.Combine(sharedAiRoot, "01_Speech_to_Text", "Whisper", "whisper-cublas-11.8.0-bin-x64") 
                    : "";

                string currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                var newPaths = new[] { runtimesDir, cuda12Dir, cudnn9Dir, sharedCuda11, toolsDir, whisperDir, baseDir };
                foreach (var p in newPaths)
                {
                    if (Directory.Exists(p))
                    {
                        if (!currentPath.Contains(p, StringComparison.OrdinalIgnoreCase))
                            currentPath = p + ";" + currentPath;
                        SetDllDirectory(p);
                    }
                }
                Environment.SetEnvironmentVariable("PATH", currentPath);
                _pathsConfigured = true;
            }
            catch
            {
                // Ignore path setup errors
            }
        }

        public static InferenceSession CreateSession(string modelPath, ProcessingDevice device = ProcessingDevice.Auto)
        {
            if (string.IsNullOrWhiteSpace(modelPath))
                throw new ArgumentNullException(nameof(modelPath));

            EnsureNativeDllPaths();

            var options = new SessionOptions
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
            };

            if (device == ProcessingDevice.NvidiaGpu)
            {
                try
                {
                    options.AppendExecutionProvider_CUDA(0);
                    Debug.WriteLine("[ONNX CUDA] AppendExecutionProvider_CUDA(0) succeeded!");
                    Console.WriteLine("[ONNX CUDA] AppendExecutionProvider_CUDA(0) succeeded!");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ONNX CUDA ERROR] {ex.Message}");
                    Console.WriteLine($"[ONNX CUDA ERROR] {ex.Message}");
                    options.Dispose();
                    throw new InvalidOperationException(
                        "تعذر تشغيل المعالجة على NVIDIA CUDA. تأكد من تثبيت تعريفات CUDA وتوفر وحدة معالجة رسوميات متوافقة.", ex);
                }
            }
            else if (device == ProcessingDevice.Auto)
            {
                try
                {
                    options.AppendExecutionProvider_CUDA(0);
                    Debug.WriteLine("[ONNX CUDA] AppendExecutionProvider_CUDA(0) succeeded in Auto mode!");
                    Console.WriteLine("[ONNX CUDA] AppendExecutionProvider_CUDA(0) succeeded in Auto mode!");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ONNX CUDA ERROR in Auto] {ex.Message}");
                    Console.WriteLine($"[ONNX CUDA ERROR in Auto] {ex.Message}");
                    // التراجع التلقائي إلى CPU عند عدم توفر CUDA
                }
            }
            // ProcessingDevice.Cpu: لا يتم إضافة CUDA، يستخدم المعالج الافتراضي CPU

            try
            {
                var avail = OrtEnv.Instance().GetAvailableProviders();
                Debug.WriteLine($"[ONNX TEST] Loaded Providers:\n{string.Join("\n", avail)}");
                Console.WriteLine($"[ONNX TEST] Loaded Providers:\n{string.Join("\n", avail)}");
            }
            catch { }

            return new InferenceSession(modelPath, options);
        }
    }
}
