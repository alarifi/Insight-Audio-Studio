using System;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Enums;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface ITranscriptionService
    {
        Task<TranscriptionResult> TranscribeAsync(
            string inputWavPath, 
            AIModelType modelType, 
            Language language, 
            Action<int>? progressCallback = null,
            CancellationToken cancellationToken = default,
            string? customBaseName = null,
            TranscriptionTask task = TranscriptionTask.TranscribeOriginal,
            ProcessingDevice device = ProcessingDevice.Auto,
            bool exportSrt = true,
            bool exportVtt = true,
            bool exportTxt = false,
            bool exportJson = false,
            bool exportLrc = false,
            Action<string>? statusCallback = null,
            string? outputDirectory = null);
    }
}
