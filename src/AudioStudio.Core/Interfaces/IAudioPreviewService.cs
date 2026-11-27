using System.Threading;
using System.Threading.Tasks;

namespace AudioStudio.Core.Interfaces
{
    public interface IAudioPreviewService
    {
        Task<string> CreatePreviewSegmentAsync(string inputPath, string outputPath, double startSeconds, double durationSeconds, CancellationToken cancellationToken = default);
        void CleanupPreviewFiles();
    }
}
