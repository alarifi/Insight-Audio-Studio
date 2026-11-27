using System;

namespace AudioStudio.Core.Models
{
    public class LicenseInfo
    {
        public bool IsActivated { get; set; }
        public string LicenseKey { get; set; } = string.Empty;
        public string LicenseHolder { get; set; } = "Free / Trial User";
        public string Edition { get; set; } = "Trial";
        public DateTime? ExpiryDate { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
        public string? Token { get; set; }
        public int DevicesActivated { get; set; }
        public int MaxDevices { get; set; } = 1;
        public string? HardwareFingerprint { get; set; }
    }
}
