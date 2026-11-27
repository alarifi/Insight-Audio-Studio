using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface IAudioProcessorService
    {
        Task<AudioStreamInfo> GetStreamInfoAsync(string filePath, CancellationToken cancellationToken = default);
        Task<string> ExtractAudioAsync(string inputVideoPath, string outputWavPath, CancellationToken cancellationToken = default);
        Task<string> ConvertAudioAsync(string inputPath, string outputPath, string format, int bitrateKbps, int sampleRate, CancellationToken cancellationToken = default);
        Task<string> CompressAudioAsync(string inputPath, string outputPath, int targetBitrateKbps, CancellationToken cancellationToken = default);
        Task<string> TrimAudioAsync(string inputPath, string outputPath, TimeSpan start, TimeSpan end, string format, int bitrateKbps, bool fadeIn, bool fadeOut, CancellationToken cancellationToken = default);
        Task<string> ProcessAudioSegmentsAsync(string inputPath, string outputPath, IReadOnlyList<AudioSegment> segments, bool extractSegments, TimeSpan totalDuration, string format, int bitrateKbps, bool fadeIn, bool fadeOut, CancellationToken cancellationToken = default);
        Task<string> MergeAudioAsync(System.Collections.Generic.IEnumerable<string> inputPaths, string outputPath, string format, int bitrateKbps, bool normalize, CancellationToken cancellationToken = default);
        Task<string> GenerateWaveformAsync(string inputPath, string outputImagePath, int width = 800, int height = 150, CancellationToken cancellationToken = default);
        Task EmbedVideoFrameAsCoverAsync(string videoPath, string audioPath, string timestamp, CancellationToken cancellationToken = default);
        Task<string> RepairAudioAsync(string inputPath, string outputPath, bool deepRepair, CancellationToken cancellationToken = default);
    }
}
