using System;
using System.Diagnostics;
using System.IO;

namespace AudioStudio.Presentation.Helpers
{
    public static class ShellHelper
    {
        public static void OpenFolder(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                if (File.Exists(path))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
                    return;
                }

                string folder = path;
                if (Path.HasExtension(path))
                {
                    folder = Path.GetDirectoryName(path) ?? path;
                }

                if (!string.IsNullOrWhiteSpace(folder))
                {
                    if (!Directory.Exists(folder))
                    {
                        Directory.CreateDirectory(folder);
                    }
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
                }
            }
            catch
            {
                // Best-effort shell opening; must never crash or block
            }
        }
    }
}
