using AudioStudio.Core.Enums;

namespace AudioStudio.Core.Models
{
    public class AppSettings
    {
        public string DefaultOutputsDirectory { get; set; } = string.Empty;
        public bool AutoOpenOutputFolder { get; set; } = true;
        public AIModelType DefaultAIModel { get; set; } = AIModelType.WhisperMedium;
        public ProcessingMode DefaultProcessingMode { get; set; } = ProcessingMode.Accurate;
        public Language DefaultLanguage { get; set; } = Language.Auto;
        public bool EnableHardwareAcceleration { get; set; } = true;
        public bool IsDarkTheme { get; set; } = true;
        public string UILanguage { get; set; } = "ar-SA"; // ar-SA or en-US
    }
}
