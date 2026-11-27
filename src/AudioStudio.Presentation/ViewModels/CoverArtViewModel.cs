using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class CoverArtViewModel : ViewModelBase
    {
        private readonly CoverArtService _coverArtService;
        private readonly CoverMetadataService _metadataService;
        private readonly ImageProcessorService _imageProcessor;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private string _currentMode = "AddCover";
        private string _coverMappingMode = "OneForAll"; // Options: OneForAll, CustomPerFile, MatchByName, ExtractFromVideo
        private string? _audioFilePath; 
        private string? _coverImagePath;
        private string _statusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";
        private string _outputPathDisplay = string.Empty;
        private bool _isProcessing;

        // Visual options
        private double _zoomFactor = 1.0;
        private bool _cropToSquare = true;
        private int _rotationDegrees = 0;
        private bool _flipHorizontal = false;
        private bool _flipVertical = false;
        private string _selectedSizePreset = "512";
        private bool _showCustomDimensions = false;
        private int _customWidth = 512;
        private int _customHeight = 512;
        private bool _sharpen = false;
        private bool _noiseReduction = false;
        private bool _contrast = false;
        private bool _brightness = false;
        private bool _saturation = false;
        private bool _autoEnhance = false;
        private bool _normalizeColors = false;

        private BitmapSource? _previewImageSource;
        private CoverPreviewModel _previewInfo = new();
        private CoverArtModel _audioInfo = new();
        private string _selectedExtractFormat = "PNG";
        private bool _embedCoverInside = true;

        private CoverArtBatchItem? _selectedBatchItem;

        public ObservableCollection<CoverArtBatchItem> BatchItems { get; } = new ObservableCollection<CoverArtBatchItem>();
        public ObservableCollection<OperationLogItem> OperationsLog { get; } = new ObservableCollection<OperationLogItem>();

        public ICommand CurrentModeCommand { get; }

        public CoverArtViewModel(
            CoverArtService coverArtService, 
            CoverMetadataService metadataService, 
            ImageProcessorService imageProcessor, 
            IStorageService storageService,
            ISettingsService? settingsService = null)
        {
            _coverArtService = coverArtService;
            _metadataService = metadataService;
            _imageProcessor = imageProcessor;
            _storageService = storageService;
            _settingsService = settingsService;

            CurrentModeCommand = new RelayCommand(mode => 
            {
                if (mode is string modeStr)
                {
                    CurrentMode = modeStr;
                }
            });

            BrowseAudioCommand = new RelayCommand(_ => BrowseAudio());
            BrowseImageCommand = new RelayCommand(_ => BrowseImage());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelection(), _ => BatchItems.Count > 0);
            RemoveImageCommand = new RelayCommand(_ => ClearImage());
            ClearLogCommand = new RelayCommand(_ => OperationsLog.Clear());
            
            Rotate90Command = new RelayCommand(_ => Rotate(90));
            Rotate180Command = new RelayCommand(_ => Rotate(180));
            Rotate270Command = new RelayCommand(_ => Rotate(270));
            FlipHorizontalCommand = new RelayCommand(_ => { FlipHorizontal = !FlipHorizontal; RefreshPreview(); });
            FlipVerticalCommand = new RelayCommand(_ => { FlipVertical = !FlipVertical; RefreshPreview(); });
            CropCommand = new RelayCommand(_ => { CropToSquare = !CropToSquare; RefreshPreview(); });
            ZoomInCommand = new RelayCommand(_ => ZoomFactor *= 1.12);
            ZoomOutCommand = new RelayCommand(_ => ZoomFactor /= 1.12);
            FitCommand = new RelayCommand(_ => ZoomFactor = 1.0);
            OriginalSizeCommand = new RelayCommand(_ => { ZoomFactor = 1.0; SelectedSizePreset = "Original"; });
            
            SaveCoverCommand = new RelayCommand(async _ => await SaveCoverAsync(), _ => CanSaveCover());
            ExtractCoverCommand = new RelayCommand(async _ => await ExtractCoverAsync(), _ => !IsProcessing && BatchItems.Count > 0);

            // Ensure initial UI states are correct
            OnPropertyChanged(nameof(IsImageDropZoneVisible));

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsProcessing)
                {
                    StatusText = Translator.GetString("EngineReadyWork", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                }
                OnPropertyChanged(nameof(SelectedFileName));
                OnPropertyChanged(nameof(ImagePreviewText));
            };
        }

        public CoverArtBatchItem? SelectedBatchItem
        {
            get => _selectedBatchItem;
            set
            {
                if (SetProperty(ref _selectedBatchItem, value))
                {
                    OnPropertyChanged(nameof(HasSelectedFile));
                    _ = RefreshSelectedBatchItemPreviewAsync();
                }
            }
        }

        public bool HasSelectedFile => BatchItems.Count > 0;
        public string SelectedFileName => BatchItems.Count == 1 ? BatchItems[0].AudioFileName : (BatchItems.Count > 1 ? string.Format(Translator.GetString("SelectedFilesCountFormat", "{0} files selected"), BatchItems.Count) : string.Empty);

        public bool IsProcessing
        {
            get => _isProcessing;
            set { SetProperty(ref _isProcessing, value); CommandManager.InvalidateRequerySuggested(); }
        }

        public string CurrentMode
        {
            get => _currentMode;
            set
            {
                if (SetProperty(ref _currentMode, value))
                {
                    OnPropertyChanged(nameof(IsAddMode));
                    OnPropertyChanged(nameof(IsExtractMode));
                    OnPropertyChanged(nameof(IsImageDropZoneVisible));
                    RefreshOutputPath();
                }
            }
        }
        
        public string CoverMappingMode
        {
            get => _coverMappingMode;
            set
            {
                if (SetProperty(ref _coverMappingMode, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                    OnPropertyChanged(nameof(IsImageDropZoneVisible));
                }
            }
        }
        
        public bool IsAddMode => _currentMode == "AddCover";
        public bool IsExtractMode => _currentMode == "ExtractCover";
        
        public bool IsImageDropZoneVisible => IsAddMode && (_coverMappingMode == "OneForAll" || _coverMappingMode == "CustomPerFile");

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }
        public string OutputPathDisplay
        {
            get => _outputPathDisplay;
            set => SetProperty(ref _outputPathDisplay, value);
        }
        public BitmapSource? PreviewImageSource
        {
            get => _previewImageSource;
            set => SetProperty(ref _previewImageSource, value);
        }
        public CoverPreviewModel PreviewInfo
        {
            get => _previewInfo;
            set => SetProperty(ref _previewInfo, value);
        }
        public CoverArtModel AudioInfo
        {
            get => _audioInfo;
            set => SetProperty(ref _audioInfo, value);
        }

        public double ZoomFactor { get => _zoomFactor; set { SetProperty(ref _zoomFactor, Math.Clamp(value, 0.25, 3.5)); OnPropertyChanged(nameof(PreviewScaleX)); OnPropertyChanged(nameof(PreviewScaleY)); } }
        public double PreviewScaleX => ZoomFactor;
        public double PreviewScaleY => ZoomFactor;
        
        public bool CropToSquare { get => _cropToSquare; set { SetProperty(ref _cropToSquare, value); RefreshPreview(); } }
        public int RotationDegrees { get => _rotationDegrees; set { SetProperty(ref _rotationDegrees, value); RefreshPreview(); } }
        public bool FlipHorizontal { get => _flipHorizontal; set { SetProperty(ref _flipHorizontal, value); RefreshPreview(); } }
        public bool FlipVertical { get => _flipVertical; set { SetProperty(ref _flipVertical, value); RefreshPreview(); } }
        
        public string SelectedSizePreset { get => _selectedSizePreset; set { if(SetProperty(ref _selectedSizePreset, value)){ ShowCustomDimensions = value == "Custom"; RefreshPreview(); RefreshOutputPath(); } } }
        public bool ShowCustomDimensions { get => _showCustomDimensions; set => SetProperty(ref _showCustomDimensions, value); }
        public int CustomWidth { get => _customWidth; set { SetProperty(ref _customWidth, Math.Max(1, value)); RefreshPreview(); } }
        public int CustomHeight { get => _customHeight; set { SetProperty(ref _customHeight, Math.Max(1, value)); RefreshPreview(); } }
        
        public bool Sharpen { get => _sharpen; set { SetProperty(ref _sharpen, value); RefreshPreview(); } }
        public bool NoiseReduction { get => _noiseReduction; set { SetProperty(ref _noiseReduction, value); RefreshPreview(); } }
        public bool Contrast { get => _contrast; set { SetProperty(ref _contrast, value); RefreshPreview(); } }
        public bool Brightness { get => _brightness; set { SetProperty(ref _brightness, value); RefreshPreview(); } }
        public bool Saturation { get => _saturation; set { SetProperty(ref _saturation, value); RefreshPreview(); } }
        public bool AutoEnhance { get => _autoEnhance; set { SetProperty(ref _autoEnhance, value); RefreshPreview(); } }
        public bool NormalizeColors { get => _normalizeColors; set { SetProperty(ref _normalizeColors, value); RefreshPreview(); } }

        public bool EmbedCoverInside { get => _embedCoverInside; set => SetProperty(ref _embedCoverInside, value); }
        public string SelectedExtractFormat { get => _selectedExtractFormat; set { if(SetProperty(ref _selectedExtractFormat, value)) RefreshOutputPath(); } }
        public string ImagePreviewText
        {
            get
            {
                if (CoverMappingMode == "CustomPerFile" && SelectedBatchItem != null)
                {
                    return string.IsNullOrWhiteSpace(SelectedBatchItem.CoverImagePath) 
                        ? string.Format(Translator.GetString("SelectImageForFile", "Select image for {0}"), SelectedBatchItem.AudioFileName) 
                        : Path.GetFileName(SelectedBatchItem.CoverImagePath);
                }
                return string.IsNullOrWhiteSpace(_coverImagePath) 
                    ? Translator.GetString("SelectCoverImage", "Select cover image") 
                    : Path.GetFileName(_coverImagePath);
            }
        }

        public ICommand BrowseAudioCommand { get; }
        public ICommand BrowseImageCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand RemoveImageCommand { get; }
        public ICommand ClearLogCommand { get; }
        public ICommand Rotate90Command { get; }
        public ICommand Rotate180Command { get; }
        public ICommand Rotate270Command { get; }
        public ICommand FlipHorizontalCommand { get; }
        public ICommand FlipVerticalCommand { get; }
        public ICommand CropCommand { get; }
        public ICommand ZoomInCommand { get; }
        public ICommand ZoomOutCommand { get; }
        public ICommand FitCommand { get; }
        public ICommand OriginalSizeCommand { get; }
        public ICommand SaveCoverCommand { get; }
        public ICommand ExtractCoverCommand { get; }

        public void AddFiles(string[] files)
        {
            foreach (var f in files)
            {
                if (File.Exists(f) && !BatchItems.Any(b => b.AudioPath == f))
                {
                    BatchItems.Add(new CoverArtBatchItem { AudioPath = f });
                }
            }
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFileName));

            if (BatchItems.Count > 0 && SelectedBatchItem == null)
            {
                SelectedBatchItem = BatchItems[0];
            }
                
            CommandManager.InvalidateRequerySuggested();
        }

        private void ClearSelection()
        {
            BatchItems.Clear();
            SelectedBatchItem = null;
            _audioFilePath = null;
            AudioInfo = new CoverArtModel();
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFileName));
            CommandManager.InvalidateRequerySuggested();
        }

        private void LoadAudioFile(string path)
        {
            _audioFilePath = path;
            StatusText = Translator.GetString("AnalyzingAudioFile", "جارٍ تحليل الملف الصوتي...");
            _ = LoadAudioAsync(path);
        }

        public void LoadCoverImage(string path)
        {
            if (CoverMappingMode == "CustomPerFile")
            {
                if (SelectedBatchItem != null)
                {
                    SelectedBatchItem.CoverImagePath = path;
                    OnPropertyChanged(nameof(ImagePreviewText));
                    StatusText = Translator.GetString("LoadingCoverImage", "جارٍ تحميل صورة الغلاف للملف...");
                    _ = LoadImageAsync(path, SelectedBatchItem);
                }
                else
                {
                    StatusText = Translator.GetString("SelectFileFromListFirst", "الرجاء تحديد ملف من القائمة أولاً");
                    MessageBox.Show(Translator.GetString("SelectFileFromListFirstMsg", "الرجاء تحديد ملف من القائمة على اليمين قبل اختيار الصورة."), "Notice", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            else
            {
                _coverImagePath = path;
                OnPropertyChanged(nameof(ImagePreviewText));
                StatusText = Translator.GetString("LoadingCoverGeneral", "جارٍ تحميل صورة الغلاف...");
                _ = LoadImageAsync(path);
            }
            CommandManager.InvalidateRequerySuggested();
        }

        private async Task LoadAudioAsync(string path)
        {
            try
            {
                AudioInfo = await _metadataService.AnalyzeAsync(path);
                
                if (AudioInfo.HasEmbeddedCover && IsExtractMode)
                {
                    PreviewInfo = await _metadataService.ExtractEmbeddedCoverPreviewAsync(path);
                    if (!string.IsNullOrWhiteSpace(PreviewInfo.EmbeddedPreviewPath))
                    {
                        var preview = await _imageProcessor.LoadImageAsync(PreviewInfo.EmbeddedPreviewPath);
                        PreviewImageSource = preview;
                    }
                }
                
                RefreshOutputPath();
                RefreshPreview();
            }
            catch (Exception ex)
            {
                StatusText = "فشل في تحليل الملف";
                Debug.WriteLine(ex);
            }
            finally
            {
                if (StatusText.Contains("تحليل")) StatusText = Translator.GetString("EngineReady", "Ready");
            }
        }

        private async Task LoadImageAsync(string path, CoverArtBatchItem? targetItem = null)
        {
            try
            {
                var src = await _imageProcessor.LoadImageAsync(path);
                PreviewInfo = new CoverPreviewModel
                {
                    SourcePath = path,
                    ProcessedPath = path,
                    Width = src.PixelWidth,
                    Height = src.PixelHeight,
                    Dpi = $"{src.DpiX:0}×{src.DpiY:0}",
                    AspectRatio = $"{src.PixelWidth}:{src.PixelHeight}"
                };
                
                var processed = await _imageProcessor.ProcessAsync(src, BuildOptions());
                
                if (targetItem != null)
                {
                    targetItem.PreviewImageSource = processed;
                    if (SelectedBatchItem == targetItem)
                    {
                        PreviewImageSource = processed;
                    }
                }
                else
                {
                    PreviewImageSource = processed;
                }
            }
            catch (Exception)
            {
                StatusText = "فشل في تحميل الصورة";
            }
            finally
            {
                if (StatusText.Contains("تحميل")) StatusText = Translator.GetString("EngineReady", "Ready");
            }
        }

        private async Task RefreshSelectedBatchItemPreviewAsync()
        {
            if (SelectedBatchItem == null) return;
            
            _audioFilePath = SelectedBatchItem.AudioPath;
            _ = LoadAudioAsync(SelectedBatchItem.AudioPath);

            if (CoverMappingMode == "CustomPerFile")
            {
                if (!string.IsNullOrWhiteSpace(SelectedBatchItem.CoverImagePath))
                {
                    await LoadImageAsync(SelectedBatchItem.CoverImagePath, SelectedBatchItem);
                }
                else
                {
                    PreviewImageSource = null;
                    PreviewInfo = new CoverPreviewModel();
                }
            }
            OnPropertyChanged(nameof(ImagePreviewText));
        }

        private void RefreshPreview()
        {
            if (CoverMappingMode == "CustomPerFile" && SelectedBatchItem != null && !string.IsNullOrWhiteSpace(SelectedBatchItem.CoverImagePath))
            {
                _ = RefreshPreviewAsync(SelectedBatchItem);
            }
            else if (!string.IsNullOrWhiteSpace(_coverImagePath) || !string.IsNullOrWhiteSpace(PreviewInfo.EmbeddedPreviewPath))
            {
                _ = RefreshPreviewAsync();
            }
        }

        private async Task RefreshPreviewAsync(CoverArtBatchItem? targetItem = null)
        {
            try
            {
                BitmapSource? input = null;

                if (targetItem != null && !string.IsNullOrWhiteSpace(targetItem.CoverImagePath))
                {
                    input = await _imageProcessor.LoadImageAsync(targetItem.CoverImagePath);
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(_coverImagePath) && File.Exists(_coverImagePath))
                        input = await _imageProcessor.LoadImageAsync(_coverImagePath);
                    else if (!string.IsNullOrWhiteSpace(PreviewInfo.EmbeddedPreviewPath) && File.Exists(PreviewInfo.EmbeddedPreviewPath))
                        input = await _imageProcessor.LoadImageAsync(PreviewInfo.EmbeddedPreviewPath);
                }

                if (input == null) return;
                var processed = await _imageProcessor.ProcessAsync(input, BuildOptions());
                
                if (targetItem != null)
                {
                    targetItem.PreviewImageSource = processed;
                    if (SelectedBatchItem == targetItem)
                        PreviewImageSource = processed;
                }
                else
                {
                    PreviewImageSource = processed;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private CoverArtEditOptions BuildOptions()
        {
            return new CoverArtEditOptions
            {
                CropToSquare = CropToSquare,
                RotationDegrees = RotationDegrees,
                FlipHorizontal = FlipHorizontal,
                FlipVertical = FlipVertical,
                ZoomFactor = ZoomFactor,
                SizePreset = SelectedSizePreset,
                CustomWidth = CustomWidth,
                CustomHeight = CustomHeight,
                Sharpen = Sharpen,
                NoiseReduction = NoiseReduction,
                Contrast = Contrast,
                Brightness = Brightness,
                Saturation = Saturation,
                AutoEnhance = AutoEnhance,
                NormalizeColors = NormalizeColors
            };
        }

        private void Rotate(int degrees)
        {
            RotationDegrees = (RotationDegrees + degrees) % 360;
            if (RotationDegrees < 0) RotationDegrees += 360;
        }

        private void BrowseAudio()
        {
            var dlg = new OpenFileDialog
            {
                Title = Translator.GetString("SelectAudioFilesPrompt", "اختر ملفات صوتية"),
                Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.opus;*.wma|All Files|*.*",
                Multiselect = true
            };
            if (dlg.ShowDialog() == true)
                AddFiles(dlg.FileNames);
        }

        private void BrowseImage()
        {
            var dlg = new OpenFileDialog
            {
                Title = Translator.GetString("SelectCoverImagePrompt", "اختر صورة الغلاف"),
                Filter = "Image Files|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tiff;*.gif|All Files|*.*"
            };
            if (dlg.ShowDialog() == true)
                LoadCoverImage(dlg.FileName);
        }

        private void ClearImage()
        {
            if (CoverMappingMode == "CustomPerFile" && SelectedBatchItem != null)
            {
                SelectedBatchItem.CoverImagePath = null;
                SelectedBatchItem.PreviewImageSource = null;
            }
            else
            {
                _coverImagePath = null;
            }
            
            PreviewImageSource = null;
            PreviewInfo = new CoverPreviewModel();
            OnPropertyChanged(nameof(ImagePreviewText));
            RefreshOutputPath();
            CommandManager.InvalidateRequerySuggested();
        }

        private void RefreshOutputPath()
        {
            if (BatchItems.Count == 0)
            {
                OutputPathDisplay = string.Empty;
                return;
            }
            string dir = _storageService.GetTaskOutputDirectory("Cover Art", BatchItems[0].AudioPath);
            OutputPathDisplay = dir;
        }

        private async Task SaveCoverAsync()
        {
            if (BatchItems.Count == 0) return;
            if (CoverMappingMode == "OneForAll" && string.IsNullOrWhiteSpace(_coverImagePath)) return;

            IsProcessing = true;
            try
            {
                string outputDir = _storageService.GetTaskOutputDirectory("Cover Art", BatchItems[0].AudioPath);
                Directory.CreateDirectory(outputDir);
                string tempFolder = _storageService.GetTempDirectory();
                
                string? globalProcessedCover = null;
                if (CoverMappingMode == "OneForAll" && !string.IsNullOrWhiteSpace(_coverImagePath))
                {
                    StatusText = "جارٍ تجهيز صورة الغلاف العامة...";
                    var source = await _imageProcessor.LoadImageAsync(_coverImagePath);
                    var processed = await _imageProcessor.ProcessAsync(source, BuildOptions());
                    globalProcessedCover = Path.Combine(tempFolder, $"cover_{Guid.NewGuid():N}.png");
                    await _imageProcessor.SaveAsync(processed, globalProcessedCover);
                }

                foreach (var item in BatchItems)
                {
                    string file = item.AudioPath;
                    string outputPath = Path.Combine(outputDir, $"{Path.GetFileNameWithoutExtension(file)}_with_cover{Path.GetExtension(file)}");
                    string? currentCover = globalProcessedCover;

                    try
                    {
                        if (CoverMappingMode == "CustomPerFile")
                        {
                            if (!string.IsNullOrWhiteSpace(item.CoverImagePath))
                            {
                                StatusText = string.Format(Translator.GetString("EmbeddingCoverForFile", "جارٍ تضمين الغلاف: {0}"), Path.GetFileName(file));
                                var source = await _imageProcessor.LoadImageAsync(item.CoverImagePath);
                                var processed = await _imageProcessor.ProcessAsync(source, BuildOptions());
                                currentCover = Path.Combine(tempFolder, $"cover_{Guid.NewGuid():N}.png");
                                await _imageProcessor.SaveAsync(processed, currentCover);
                            }
                            else
                            {
                                throw new Exception(Translator.GetString("NoCustomImageAssigned", "لم يتم تعيين صورة مخصصة لهذا الملف."));
                            }
                        }
                        else if (CoverMappingMode == "MatchByName")
                        {
                            StatusText = string.Format(Translator.GetString("EmbeddingCoverForFile", "جارٍ تضمين الغلاف: {0}"), Path.GetFileName(file));
                            string audioDir = Path.GetDirectoryName(file)!;
                            string audioName = Path.GetFileNameWithoutExtension(file);
                            
                            // Look for matching images
                            string[] ext = { ".jpg", ".png", ".jpeg", ".webp", ".bmp" };
                            string? matchedImg = null;
                            foreach(var e in ext)
                            {
                                string tryPath = Path.Combine(audioDir, audioName + e);
                                if (File.Exists(tryPath))
                                {
                                    matchedImg = tryPath;
                                    break;
                                }
                            }
                            
                            if (matchedImg != null)
                            {
                                var source = await _imageProcessor.LoadImageAsync(matchedImg);
                                var processed = await _imageProcessor.ProcessAsync(source, BuildOptions());
                                currentCover = Path.Combine(tempFolder, $"cover_{Guid.NewGuid():N}.png");
                                await _imageProcessor.SaveAsync(processed, currentCover);
                            }
                            else
                            {
                                throw new Exception(Translator.GetString("NoMatchingImageFound", "لم يتم العثور على صورة تطابق اسم الملف."));
                            }
                        }
                        else if (CoverMappingMode == "ExtractFromVideo")
                        {
                            StatusText = string.Format(Translator.GetString("EmbeddingCoverForFile", "جارٍ تضمين الغلاف: {0}"), Path.GetFileName(file));
                            string audioDir = Path.GetDirectoryName(file)!;
                            string audioName = Path.GetFileNameWithoutExtension(file);
                            string matchedVideo = Path.Combine(audioDir, audioName + ".mp4");
                            
                            if (File.Exists(matchedVideo))
                            {
                                currentCover = Path.Combine(tempFolder, $"extracted_cover_{Guid.NewGuid():N}.png");
                                await _coverArtService.ExtractCoverPreviewAsync(matchedVideo, currentCover);
                                
                                var source = await _imageProcessor.LoadImageAsync(currentCover);
                                var processed = await _imageProcessor.ProcessAsync(source, BuildOptions());
                                await _imageProcessor.SaveAsync(processed, currentCover);
                            }
                            else
                            {
                                throw new Exception(Translator.GetString("NoMatchingVideoFound", "لم يتم العثور على ملف فيديو مطابق (MP4)."));
                            }
                        }

                        if (currentCover == null)
                        {
                            throw new Exception(Translator.GetString("NoImagePathAvailable", "لا يوجد مسار صورة متاح للاستخدام."));
                        }

                        StatusText = string.Format(Translator.GetString("EmbeddingCoverForFile", "جارٍ تضمين الغلاف: {0}"), Path.GetFileName(file));
                        await _coverArtService.EmbedCoverAsync(file, currentCover, outputPath);
                        OperationsLog.Add(new OperationLogItem
                        {
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            Message = string.Format(Translator.GetString("EmbedCoverSuccess", "نجاح تضمين الغلاف لملف: {0}"), Path.GetFileName(file)),
                            IsSuccess = true
                        });
                    }
                    catch (Exception ex)
                    {
                        OperationsLog.Add(new OperationLogItem
                        {
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            Message = string.Format(Translator.GetString("EmbedCoverFailed", "فشل تضمين الغلاف لملف {0}: {1}"), Path.GetFileName(file), ex.Message),
                            IsSuccess = false
                        });
                    }
                }

                StatusText = Translator.GetString("EmbedCoverStatusSuccess", "اكتملت العملية");
                OutputPathDisplay = outputDir;
                if (_settingsService?.Settings.AutoOpenOutputFolder ?? true)
                {
                    ShellHelper.OpenFolder(outputDir);
                }
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("EmbedCoverStatusFailed", "فشل تضمين الغلاف");
                MessageBox.Show(ex.Message, "Cover Art", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsProcessing = false;
            }
        }

        private async Task ExtractCoverAsync()
        {
            if (BatchItems.Count == 0) return;

            IsProcessing = true;
            try
            {
                var tempFolder = _storageService.GetTempDirectory();
                Directory.CreateDirectory(tempFolder);
                string outputDir = _storageService.GetTaskOutputDirectory("Cover Art", BatchItems[0].AudioPath);
                Directory.CreateDirectory(outputDir);
                string extension = SelectedExtractFormat.ToLower() == "jpg" ? ".jpg" : (SelectedExtractFormat.ToLower() == "webp" ? ".webp" : ".png");

                foreach (var item in BatchItems)
                {
                    string file = item.AudioPath;
                    StatusText = string.Format(Translator.GetString("ExtractingCoverForFile", "جارٍ استخراج الغلاف: {0}"), Path.GetFileName(file));
                    try
                    {
                        string tempExtract = Path.Combine(tempFolder, $"extracted_cover_{Guid.NewGuid():N}.png");
                        await _coverArtService.ExtractCoverPreviewAsync(file, tempExtract);

                        var source = await _imageProcessor.LoadImageAsync(tempExtract);
                        string outputPath = Path.Combine(outputDir, $"{Path.GetFileNameWithoutExtension(file)}_cover{extension}");
                        await _imageProcessor.SaveAsync(source, outputPath);

                        OperationsLog.Add(new OperationLogItem
                        {
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            Message = string.Format(Translator.GetString("ExtractCoverSuccess", "نجاح استخراج الغلاف من ملف: {0}"), Path.GetFileName(file)),
                            IsSuccess = true
                        });
                    }
                    catch (Exception ex)
                    {
                        OperationsLog.Add(new OperationLogItem
                        {
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            Message = string.Format(Translator.GetString("ExtractCoverFailed", "فشل استخراج الغلاف من ملف {0}: {1}"), Path.GetFileName(file), ex.Message),
                            IsSuccess = false
                        });
                    }
                }

                OutputPathDisplay = outputDir;
                StatusText = Translator.GetString("EmbedCoverStatusSuccess", "اكتملت العملية");
                if ((_settingsService?.Settings.AutoOpenOutputFolder ?? true) && !string.IsNullOrWhiteSpace(outputDir))
                {
                    ShellHelper.OpenFolder(outputDir);
                }
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("ExtractCoverStatusFailed", "فشل استخراج الغلاف");
                MessageBox.Show(ex.Message, "Cover Art", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsProcessing = false;
            }
        }

        private bool CanSaveCover()
        {
            if (IsProcessing || BatchItems.Count == 0) return false;
            if (_coverMappingMode == "OneForAll")
                return !string.IsNullOrWhiteSpace(_coverImagePath);
            if (_coverMappingMode == "CustomPerFile")
                return BatchItems.Any(b => !string.IsNullOrWhiteSpace(b.CoverImagePath)) || !string.IsNullOrWhiteSpace(_coverImagePath);
            return true;
        }
    }
}
