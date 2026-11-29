using System;
using System.IO;

namespace AudioStudio.Infrastructure.Services
{
    /// <summary>
    /// كاشف الموارد المشتركة المركزي (Shared AI Models & Tools Resolver)
    /// يربط التطبيق تلقائياً بترسانة الموارد المشتركة المركزية لمنع تكرار النماذج وتوفير مساحة التخزين.
    /// </summary>
    public static class SharedResourceResolver
    {
        private static readonly string[] CentralCandidates =
        {
            @"E:\PortableApps\insight software\AI Models",
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\..\AI Models")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\AI Models")),
            Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, @"..\AI Models")),
            Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, @"..\..\AI Models"))
        };

        private static string? _cachedSharedAiRoot;

        public static string? GetSharedAiModelsRoot()
        {
            if (_cachedSharedAiRoot != null && Directory.Exists(_cachedSharedAiRoot))
                return _cachedSharedAiRoot;

            string? envPath = Environment.GetEnvironmentVariable("INSIGHT_AI_MODELS_PATH");
            if (!string.IsNullOrWhiteSpace(envPath) && Directory.Exists(envPath))
            {
                _cachedSharedAiRoot = envPath;
                return _cachedSharedAiRoot;
            }

            foreach (var candidate in CentralCandidates)
            {
                if (Directory.Exists(candidate))
                {
                    _cachedSharedAiRoot = candidate;
                    return _cachedSharedAiRoot;
                }
            }

            return null;
        }

        // ResolveWhisperModel moved next to GetWhisperModelsTargetDirectory above

        public static string GetUserToolsDirectory() => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Insight Audio Studio",
            "tools");

        public static string ResolveKimVocalModel(string localFallbackPath)
        {
            if (File.Exists(localFallbackPath))
                return localFallbackPath;

            string userModelPath = Path.Combine(GetUserToolsDirectory(), "Kim_Vocal_2.onnx");
            if (File.Exists(userModelPath))
                return userModelPath;

            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedModelPath = Path.Combine(sharedRoot, "01_Speech_to_Text", "Vocal_Remover_UVR", "Kim_Vocal_2.onnx");
                if (File.Exists(sharedModelPath))
                    return sharedModelPath;
            }

            return localFallbackPath;
        }

        public static string GetKimVocalTargetPath(string localToolsDir)
        {
            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedDir = Path.Combine(sharedRoot, "01_Speech_to_Text", "Vocal_Remover_UVR");
                Directory.CreateDirectory(sharedDir);
                return Path.Combine(sharedDir, "Kim_Vocal_2.onnx");
            }

            string writableDir = OfficialToolDownloader.GetWritableToolsDirectory(localToolsDir);
            return Path.Combine(writableDir, "Kim_Vocal_2.onnx");
        }

        public static string ResolveVoskModel(string modelFolderName, string localFallbackDir)
        {
            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedVoskPath = Path.Combine(sharedRoot, "01_Speech_to_Text", "Vosk", "models", modelFolderName);
                if (Directory.Exists(sharedVoskPath))
                    return sharedVoskPath;
            }

            return Path.Combine(localFallbackDir, modelFolderName);
        }

        public static string? ResolveWhisperSharedDirectory()
        {
            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedWhisperPath = Path.Combine(sharedRoot, "01_Speech_to_Text", "Whisper");
                if (Directory.Exists(sharedWhisperPath))
                    return sharedWhisperPath;
            }

            return null;
        }

        public static string GetWhisperModelsTargetDirectory(string localToolsDir)
        {
            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedModelsDir = Path.Combine(sharedRoot, "01_Speech_to_Text", "Whisper", "models");
                Directory.CreateDirectory(sharedModelsDir);
                return sharedModelsDir;
            }

            string writableToolsDir = OfficialToolDownloader.GetWritableToolsDirectory(localToolsDir);
            string localModelsDir = Path.Combine(writableToolsDir, "Whisper", "models");
            Directory.CreateDirectory(localModelsDir);
            return localModelsDir;
        }

        public static string ResolveWhisperModel(string fileName, string localFallbackDir)
        {
            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedModelPath = Path.Combine(sharedRoot, "01_Speech_to_Text", "Whisper", "models", fileName);
                if (File.Exists(sharedModelPath))
                    return sharedModelPath;
            }

            string userModelPath = Path.Combine(GetUserToolsDirectory(), "Whisper", "models", fileName);
            if (File.Exists(userModelPath))
                return userModelPath;

            return Path.Combine(localFallbackDir, fileName);
        }

        public static string ResolveFfmpegExecutable(string toolsDirectory, string executableName = "ffmpeg.exe")
        {
            string localPath = Path.Combine(toolsDirectory, executableName);
            if (File.Exists(localPath))
                return localPath;

            string userPath = Path.Combine(GetUserToolsDirectory(), executableName);
            if (File.Exists(userPath))
                return userPath;

            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string[] ffmpegCandidates =
                {
                    Path.Combine(sharedRoot, "15_ffmpeg_ffprobe_ffplay", executableName),
                    Path.Combine(sharedRoot, "15_ffmpeg_ffprobe_ffplay", "167", executableName),
                    Path.Combine(sharedRoot, "15_ffmpeg_ffprobe_ffplay", "91", executableName)
                };
                foreach (var candidate in ffmpegCandidates)
                {
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrWhiteSpace(pathEnv))
            {
                foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = Path.Combine(dir.Trim(), executableName);
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            return localPath;
        }

        public static string ResolveVoskDirectory(string toolsDirectory)
        {
            string localVosk = Path.Combine(toolsDirectory, "vosk");
            if (File.Exists(Path.Combine(localVosk, "InsightVoskRunnerSrt.exe")))
                return localVosk;

            string? sharedRoot = GetSharedAiModelsRoot();
            if (sharedRoot != null)
            {
                string sharedVosk = Path.Combine(sharedRoot, "01_Speech_to_Text", "Vosk");
                if (File.Exists(Path.Combine(sharedVosk, "InsightVoskRunnerSrt.exe")))
                    return sharedVosk;
            }

            return localVosk;
        }
    }
}
