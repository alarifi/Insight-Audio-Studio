using System;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Enums;

namespace AudioStudio.Core.Interfaces
{
    public interface IVocalSeparatorService
    {
        Task<(string cleanVoicePath, string isolatedMusicPath)> SeparateVocalsAsync(
            string inputWavPath, 
            string outputDirectory, 
            string baseFileName, 
            Action<int>? progressCallback = null,
            CancellationToken cancellationToken = default,
            ProcessingDevice device = ProcessingDevice.Auto);
    }
}
