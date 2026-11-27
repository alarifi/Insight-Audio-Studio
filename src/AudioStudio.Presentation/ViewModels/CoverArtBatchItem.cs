using System.IO;
using System.Windows.Media.Imaging;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public class CoverArtBatchItem : ViewModelBase
    {
        private string _audioPath = string.Empty;
        private string? _coverImagePath;
        private BitmapSource? _previewImageSource;
        private bool _isProcessing;
        private bool _isSuccess;
        private string _statusMessage = string.Empty;

        public string AudioPath
        {
            get => _audioPath;
            set
            {
                if (SetProperty(ref _audioPath, value))
                {
                    OnPropertyChanged(nameof(AudioFileName));
                }
            }
        }

        public string AudioFileName => Path.GetFileName(_audioPath);

        public string? CoverImagePath
        {
            get => _coverImagePath;
            set
            {
                if (SetProperty(ref _coverImagePath, value))
                {
                    OnPropertyChanged(nameof(HasCustomCover));
                }
            }
        }

        public bool HasCustomCover => !string.IsNullOrWhiteSpace(_coverImagePath);

        public BitmapSource? PreviewImageSource
        {
            get => _previewImageSource;
            set => SetProperty(ref _previewImageSource, value);
        }

        public bool IsProcessing
        {
            get => _isProcessing;
            set => SetProperty(ref _isProcessing, value);
        }

        public bool IsSuccess
        {
            get => _isSuccess;
            set => SetProperty(ref _isSuccess, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }
    }
}
