using System;
using System.IO;

namespace AudioStudio.Presentation.Helpers
{
    public static class PathHelper
    {
        public static string FormatDisplayPath(string? fullPath)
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
                // Fallback to original path on any inspection failure
            }

            return fullPath;
        }
    }
}
