using System;
using System.IO;
using AudioStudio.Core.Interfaces;

namespace AudioStudio.Infrastructure.Services
{
    public class OutputPathResolver : IOutputPathResolver
    {
        private readonly ISettingsService? _settingsService;

        public OutputPathResolver(ISettingsService? settingsService = null)
        {
            _settingsService = settingsService;
        }

        public string GetDefaultBaseOutputsDirectory()
        {
            if (_settingsService != null && !string.IsNullOrWhiteSpace(_settingsService.Settings.DefaultOutputsDirectory))
            {
                return _settingsService.Settings.DefaultOutputsDirectory;
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Insight Audio Studio");
        }

        public string ResolveOutputDirectory(string taskSubfolder, int outputFolderModeIndex, string? sourceFilePath = null, string? customFolderPath = null)
        {
            string baseDefaultDir = Path.Combine(GetDefaultBaseOutputsDirectory(), taskSubfolder);

            string resolvedDir;
            switch (outputFolderModeIndex)
            {
                case 1: // SourceDir
                    if (!string.IsNullOrWhiteSpace(sourceFilePath))
                    {
                        string? srcDir = Path.GetDirectoryName(sourceFilePath);
                        resolvedDir = !string.IsNullOrWhiteSpace(srcDir) ? srcDir : baseDefaultDir;
                    }
                    else
                    {
                        resolvedDir = baseDefaultDir;
                    }
                    break;

                case 2: // SubDir inside source dir
                    if (!string.IsNullOrWhiteSpace(sourceFilePath))
                    {
                        string? srcDir = Path.GetDirectoryName(sourceFilePath);
                        resolvedDir = !string.IsNullOrWhiteSpace(srcDir)
                            ? Path.Combine(srcDir, taskSubfolder)
                            : baseDefaultDir;
                    }
                    else
                    {
                        resolvedDir = baseDefaultDir;
                    }
                    break;

                case 3: // Custom
                    resolvedDir = !string.IsNullOrWhiteSpace(customFolderPath)
                        ? customFolderPath
                        : baseDefaultDir;
                    break;

                case 0: // Default
                default:
                    resolvedDir = baseDefaultDir;
                    break;
            }

            try
            {
                if (!Directory.Exists(resolvedDir))
                {
                    Directory.CreateDirectory(resolvedDir);
                }
            }
            catch
            {
                // Graceful fallback to default base directory if creation fails
                try
                {
                    Directory.CreateDirectory(baseDefaultDir);
                    resolvedDir = baseDefaultDir;
                }
                catch
                {
                    // Fallback to temp if documents is inaccessible
                    resolvedDir = Path.Combine(Path.GetTempPath(), "Insight Audio Studio", taskSubfolder);
                    try { Directory.CreateDirectory(resolvedDir); } catch { }
                }
            }

            return resolvedDir;
        }

        public string FormatDisplayPath(string? fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath)) return string.Empty;

            try
            {
                string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(myDocs) && fullPath.StartsWith(myDocs, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = fullPath.Substring(myDocs.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    return Path.Combine("Documents", rel);
                }

                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(userProfile) && fullPath.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = fullPath.Substring(userProfile.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    return Path.Combine("~", rel);
                }
            }
            catch
            {
                // Fallback to raw string
            }

            return fullPath;
        }

        public string GetUniqueFilePath(string directory, string fileNameWithoutExtension, string extension)
        {
            string ext = extension.TrimStart('.');
            if (!string.IsNullOrWhiteSpace(ext))
            {
                ext = "." + ext;
            }

            string sanitizedBase = SanitizeFileName(fileNameWithoutExtension, "Output");
            string testPath = Path.Combine(directory, $"{sanitizedBase}{ext}");
            if (!File.Exists(testPath))
            {
                return testPath;
            }

            int counter = 1;
            while (true)
            {
                testPath = Path.Combine(directory, $"{sanitizedBase}_{counter}{ext}");
                if (!File.Exists(testPath))
                {
                    return testPath;
                }
                counter++;
            }
        }

        public string SanitizeFileName(string? fileName, string fallback = "Output")
        {
            if (string.IsNullOrWhiteSpace(fileName)) return fallback;

            string name = fileName.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }

            name = name.Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(name))
            {
                return fallback;
            }

            const int maxLen = 120;
            return name.Length <= maxLen ? name : name[..maxLen].TrimEnd();
        }
    }
}
