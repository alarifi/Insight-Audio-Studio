using System.Threading.Tasks;
using AudioStudio.Core.Models;

namespace AudioStudio.Core.Interfaces
{
    public interface ILicenseService
    {
        Task<LicenseInfo> GetCurrentLicenseAsync();
        Task<bool> ActivateLicenseAsync(string key);
        Task DeactivateLicenseAsync();
        string? LastErrorMessage { get; }
        string HardwareFingerprint { get; }
    }
}
