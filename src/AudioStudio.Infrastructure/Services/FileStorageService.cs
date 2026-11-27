using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;

namespace AudioStudio.Infrastructure.Services
{
    public sealed class FileStorageService : IStorageService
    {
        private readonly string _rootDirectory;
        private string _outputsDirectory;
        private readonly string _applicationDataDirectory;
        private readonly string _tempDirectory;
        private readonly string _toolsDirectory;

        public FileStorageService()
        {
            _rootDirectory = ResolveRootDirectory();
            _outputsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Insight Audio Studio");
            _applicationDataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Insight Audio Studio");
            _tempDirectory = Path.Combine(_applicationDataDirectory, "temp");
            _toolsDirectory = Path.Combine(_rootDirectory, "tools");

            Directory.CreateDirectory(_outputsDirectory);
            Directory.CreateDirectory(_applicationDataDirectory);
            Directory.CreateDirectory(_tempDirectory);

            if (!Directory.Exists(_toolsDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"لم يتم العثور على مجلد tools. المسار المتوقع: {_toolsDirectory}");
            }
        }

        public string GetOutputsDirectory() => _outputsDirectory;

        public void SetOutputsDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Insight Audio Studio");
            }
            _outputsDirectory = path;
            try { Directory.CreateDirectory(_outputsDirectory); } catch { }
        }
        public string GetApplicationDataDirectory() => _applicationDataDirectory;

        public string GetTaskOutputDirectory(string taskName, string? sourceFilePath = null)
        {
            string safeTaskName = SanitizePathSegment(taskName, "Output");
            string directory = Path.Combine(_outputsDirectory, safeTaskName);

            if (!string.IsNullOrWhiteSpace(sourceFilePath))
            {
                string sourceName = Path.GetFileNameWithoutExtension(sourceFilePath);
                directory = Path.Combine(directory, SanitizePathSegment(sourceName, "Untitled"));
            }

            Directory.CreateDirectory(directory);
            return directory;
        }

        public string GetTempDirectory() => _tempDirectory;
        public string GetToolsDirectory() => _toolsDirectory;

        public async Task CleanTempDirectoryAsync()
        {
            await Task.Run(() =>
            {
                if (!Directory.Exists(_tempDirectory)) return;

                foreach (string file in Directory.GetFiles(_tempDirectory))
                {
                    try { File.Delete(file); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            });
        }

        private static string SanitizePathSegment(string? value, string fallback)
        {
            string result = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                result = result.Replace(invalid, '_');
            }

            result = result.Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(result))
                result = fallback;

            const int maxSegmentLength = 80;
            return result.Length <= maxSegmentLength
                ? result
                : result[..maxSegmentLength].TrimEnd();
        }

        private static string ResolveRootDirectory()
        {
            string? configured = Environment.GetEnvironmentVariable("AUDIOSTUDIO_HOME");
            if (!string.IsNullOrWhiteSpace(configured) &&
                Directory.Exists(Path.Combine(configured, "tools")))
            {
                return Path.GetFullPath(configured);
            }

            var starts = new List<string>
            {
                AppContext.BaseDirectory,
                Environment.CurrentDirectory
            };

            foreach (string start in starts)
            {
                string? current = Path.GetFullPath(start);
                while (!string.IsNullOrWhiteSpace(current))
                {
                    if (Directory.Exists(Path.Combine(current, "tools")))
                        return current;

                    DirectoryInfo? parent = Directory.GetParent(current);
                    current = parent?.FullName;
                }
            }

            throw new DirectoryNotFoundException(
                "تعذر تحديد مجلد البرنامج الذي يحتوي على tools. " +
                "شغّل البرنامج من مجلد المشروع أو عرّف المتغير AUDIOSTUDIO_HOME.");
        }
    }
}
