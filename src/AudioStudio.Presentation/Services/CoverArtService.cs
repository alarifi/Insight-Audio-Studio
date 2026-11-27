using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;

namespace AudioStudio.Presentation.Services
{
    public class CoverArtService
    {
        private readonly IStorageService _storageService;

        public CoverArtService(IStorageService storageService)
        {
            _storageService = storageService;
        }

        public async Task<string> EmbedCoverAsync(string audioPath, string coverImagePath, string outputPath, CancellationToken cancellationToken = default)
        {
            var ffmpeg = Path.Combine(_storageService.GetToolsDirectory(), "ffmpeg.exe");
            if (!File.Exists(ffmpeg))
                throw new FileNotFoundException("ffmpeg.exe was not found.", ffmpeg);

            string args = $"-y -i \"{audioPath}\" -i \"{coverImagePath}\" -map 0:a -map 1:v -c:a copy -c:v png -disposition:v:0 attached_pic -map_metadata 0 \"{outputPath}\"";
            await RunProcessAsync(ffmpeg, args, cancellationToken);

            if (!File.Exists(outputPath))
                throw new InvalidOperationException("Failed to embed cover artwork.");

            return outputPath;
        }

        public async Task<string> ExtractCoverPreviewAsync(string audioPath, string outputPath, CancellationToken cancellationToken = default)
        {
            var ffmpeg = Path.Combine(_storageService.GetToolsDirectory(), "ffmpeg.exe");
            if (!File.Exists(ffmpeg))
                throw new FileNotFoundException("ffmpeg.exe was not found.", ffmpeg);

            string args = $"-y -i \"{audioPath}\" -map 0:v:0 -c copy \"{outputPath}\"";
            await RunProcessAsync(ffmpeg, args, cancellationToken);

            if (!File.Exists(outputPath))
                throw new InvalidOperationException("Failed to extract embedded cover.");

            return outputPath;
        }

        private static async Task RunProcessAsync(string exePath, string arguments, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = psi };
            var errorBuilder = new System.Text.StringBuilder();
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(errorBuilder.ToString().Trim());
            }
        }
    }
}
