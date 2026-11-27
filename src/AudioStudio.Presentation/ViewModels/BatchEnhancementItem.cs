using System.IO;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public class BatchEnhancementItem : ViewModelBase
    {
        private string _statusText = Translator.GetString("BatchStatusWaiting", "Waiting");
        private string _statusKind = "Waiting";
        private int _progressValue;
        private string _outputPath = string.Empty;

        public string FilePath { get; init; } = string.Empty;
        public string FileName => Path.GetFileName(FilePath);

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public string StatusKind
        {
            get => _statusKind;
            set => SetProperty(ref _statusKind, value);
        }

        public int ProgressValue
        {
            get => _progressValue;
            set => SetProperty(ref _progressValue, value);
        }

        public string OutputPath
        {
            get => _outputPath;
            set => SetProperty(ref _outputPath, value);
        }
    }
}
