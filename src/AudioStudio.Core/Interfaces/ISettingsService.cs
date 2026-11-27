using System;
using System.Threading.Tasks;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface ISettingsService
    {
        AppSettings Settings { get; }
        string GetDefaultBaseOutputsDirectory();
        void SaveSettings();
        Task SaveSettingsAsync();
        event Action<AppSettings>? SettingsChanged;
    }
}
