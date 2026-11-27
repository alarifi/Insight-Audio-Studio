using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Enums;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public sealed class TranscriptionService : ITranscriptionService
    {
        private readonly WhisperService _whisperService;
        private readonly IStorageService _storageService;

        public TranscriptionService(IStorageService storageService)
        {
            _storageService = storageService ?? throw new ArgumentNullException(nameof(storageService));
            _whisperService = new WhisperService(storageService);
        }

        public Task<TranscriptionResult> TranscribeAsync(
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
            string? outputDirectory = null)
        {
            string baseName = !string.IsNullOrWhiteSpace(customBaseName)
                ? customBaseName
                : Path.GetFileNameWithoutExtension(inputWavPath);

            string resolvedOutputDirectory = string.IsNullOrWhiteSpace(outputDirectory)
                ? _storageService.GetTaskOutputDirectory("Transcription", inputWavPath)
                : outputDirectory;
            Directory.CreateDirectory(resolvedOutputDirectory);

            string outputSrtPath = Path.Combine(
                resolvedOutputDirectory,
                $"{baseName}_Subtitles.srt");

            return _whisperService.TranscribeAsync(
                inputWavPath,
                modelType,
                language,
                outputSrtPath,
                progressCallback,
                cancellationToken,
                task,
                device,
                exportSrt,
                exportVtt,
                exportTxt,
                exportJson,
                exportLrc,
                statusCallback);
        }
    }
}
