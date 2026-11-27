using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface IAudioEffectsService
    {
        Task<string> ApplyEffectsAsync(string inputPath, string outputPath, AudioEffectSettings settings, CancellationToken cancellationToken = default);
    }
}
