using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AudioStudio.Infrastructure.Services
{
    /// <summary>
    /// موفّر التحميل الرسمي الموحد للأدوات ونماذج الذكاء الاصطناعي عند الطلب مع تتبع التقدم.
    /// </summary>
    public static class OfficialToolDownloader
    {
        public const string FfmpegEssentialsZipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        public const string KimVocalModelUrl = "https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/Kim_Vocal_2.onnx";

        public static string GetWritableToolsDirectory(string localToolsDir)
        {
            if (IsDirectoryWritable(localToolsDir))
                return localToolsDir;

            string userToolsDir = SharedResourceResolver.GetUserToolsDirectory();
            Directory.CreateDirectory(userToolsDir);
            return userToolsDir;
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, $".write_test_{Guid.NewGuid():N}.tmp");
                using (File.Create(probe)) { }
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<string> DownloadFileAsync(
            string url,
            string finalPath,
            IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>? progress = null,
            CancellationToken cancellationToken = default)
        {
            string? dir = Path.GetDirectoryName(finalPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            string tempPath = finalPath + ".downloading";
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromHours(4) };
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? -1L;
            long downloadedBytes = 0L;

            try
            {
                await using (var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                    {
                        await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        downloadedBytes += read;
                        double percent = totalBytes > 0 ? (double)downloadedBytes * 100.0 / totalBytes : 0.0;
                        progress?.Report((percent, downloadedBytes, totalBytes));
                    }
                }

                if (File.Exists(finalPath))
                    File.Delete(finalPath);
                File.Move(tempPath, finalPath);
                return finalPath;
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
                throw;
            }
        }

        public static async Task<string> DownloadKimVocalModelAsync(
            string localToolsDir,
            IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>? progress = null,
            CancellationToken cancellationToken = default)
        {
            string targetPath = SharedResourceResolver.GetKimVocalTargetPath(localToolsDir);
            return await DownloadFileAsync(KimVocalModelUrl, targetPath, progress, cancellationToken);
        }

        public static async Task<string> DownloadFfmpegSuiteAsync(
            string localToolsDir,
            IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>? progress = null,
            CancellationToken cancellationToken = default)
        {
            string targetDir = GetWritableToolsDirectory(localToolsDir);
            string zipPath = Path.Combine(targetDir, $"ffmpeg_essentials_{Guid.NewGuid():N}.zip");

            try
            {
                await DownloadFileAsync(FfmpegEssentialsZipUrl, zipPath, progress, cancellationToken);

                await Task.Run(() =>
                {
                    using var archive = ZipFile.OpenRead(zipPath);
                    foreach (var exeName in new[] { "ffmpeg.exe", "ffprobe.exe" })
                    {
                        var entry = archive.Entries.FirstOrDefault(e =>
                            e.FullName.EndsWith("/bin/" + exeName, StringComparison.OrdinalIgnoreCase) ||
                            e.FullName.Equals(exeName, StringComparison.OrdinalIgnoreCase));

                        if (entry != null)
                        {
                            string destPath = Path.Combine(targetDir, exeName);
                            entry.ExtractToFile(destPath, overwrite: true);
                        }
                    }
                }, cancellationToken);

                return targetDir;
            }
            finally
            {
                if (File.Exists(zipPath))
                {
                    try { File.Delete(zipPath); } catch { }
                }
            }
        }
    }
}
