using System;
using System.Diagnostics;
using System.IO;
using AudioStudio.Core.Enums;

namespace AudioStudio.Infrastructure.Services
{
    /// <summary>
    /// خدمة كشف عتاد الجهاز (Hardware Detection) وتحديد مواصفات كارت الشاشة NVIDIA وحالة CUDA والمزود الفعال.
    /// </summary>
    public static class HardwareDetectionService
    {
        public static string GetGpuName()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=name --format=csv,noheader",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    string output = proc.StandardOutput.ReadLine()?.Trim() ?? string.Empty;
                    proc.WaitForExit(2000);
                    if (!string.IsNullOrEmpty(output))
                    {
                        return output;
                    }
                }
            }
            catch
            {
                // لم يتم العثور على nvidia-smi أو حدث خطأ
            }

            return "NVIDIA GPU (أو المعالج المركزي CPU)";
        }

        public static bool IsCudaAvailable()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "-L",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2000);
                    return proc.ExitCode == 0 && output.Contains("GPU");
                }
            }
            catch
            {
            }

            return false;
        }

        public static string GetProviderDescription(ProcessingDevice selectedDevice)
        {
            bool cudaAvailable = IsCudaAvailable();

            return selectedDevice switch
            {
                ProcessingDevice.NvidiaGpu => "CUDAExecutionProvider (NVIDIA GPU)",
                ProcessingDevice.Cpu => "CPUExecutionProvider (AVX2 / Multi-Threaded)",
                _ => cudaAvailable ? "CUDAExecutionProvider (NVIDIA GPU - Auto)" : "CPUExecutionProvider (AVX2 - Auto Fallback)"
            };
        }

        public static string GetHardwareStatusText(ProcessingDevice selectedDevice)
        {
            string gpuName = GetGpuName();
            bool cuda = IsCudaAvailable();
            string provider = GetProviderDescription(selectedDevice);
            string cudaStatusText = cuda ? "متوفر (CUDA Ready)" : "غير متوفر (CPU Only)";

            return $"GPU: {gpuName} | Provider: {provider} | CUDA: {cudaStatusText}";
        }
    }
}
