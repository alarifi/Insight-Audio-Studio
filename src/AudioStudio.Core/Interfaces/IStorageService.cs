using System.Threading.Tasks;

namespace AudioStudio.Core.Interfaces
{
    public interface IStorageService
    {
        string GetOutputsDirectory();
        void SetOutputsDirectory(string path);
        string GetTaskOutputDirectory(string taskName, string? sourceFilePath = null);
        string GetApplicationDataDirectory();
        string GetTempDirectory();
        string GetToolsDirectory();
        Task CleanTempDirectoryAsync();
    }
}
