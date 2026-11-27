using System;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface IAudioEnhancementService
    {
        Task<AudioAnalysisResult> AnalyzeAudioAsync(string inputPath, CancellationToken cancellationToken = default);
        Task<string> EnhanceAudioAsync(
            string inputPath,
            string outputPath,
            AudioEnhancementSettings settings,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default);
    }
}
