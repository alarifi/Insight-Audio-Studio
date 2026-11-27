using System;
using System.IO;

namespace AudioStudio.Core.Interfaces
{
    public interface IOutputPathResolver
    {
        string GetDefaultBaseOutputsDirectory();
        string ResolveOutputDirectory(string taskSubfolder, int outputFolderModeIndex, string? sourceFilePath = null, string? customFolderPath = null);
        string FormatDisplayPath(string? fullPath);
        string GetUniqueFilePath(string directory, string fileNameWithoutExtension, string extension);
        string SanitizeFileName(string? fileName, string fallback = "Output");
    }
}
