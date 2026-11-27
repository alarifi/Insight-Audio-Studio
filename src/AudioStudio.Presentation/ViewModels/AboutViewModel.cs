using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class AboutViewModel : ViewModelBase
    {
        private readonly ILicenseService _licenseService;
        private LicenseInfo _license = new();
        private string _inputKey = string.Empty;
        private string _statusText = string.Empty;
        private string _detailsText = string.Empty;
        private bool _isBusy;

        public AboutViewModel(ILicenseService licenseService)
        {
            _licenseService = licenseService;
            ActivateCommand = new RelayCommand(async _ => await ActivateAsync(), _ => !IsBusy && !string.IsNullOrWhiteSpace(InputKey));
            DeactivateCommand = new RelayCommand(async _ => await DeactivateAsync(), _ => !IsBusy && License.IsActivated);
            CopyFingerprintCommand = new RelayCommand(_ => CopyFingerprint());

            _ = LoadLicenseAsync();

            LanguageService.LanguageChanged += _ =>
            {
                UpdateStatusText();
            };
        }

        public LicenseInfo License
        {
            get => _license;
            set
            {
                if (SetProperty(ref _license, value))
                {
                    OnPropertyChanged(nameof(IsActivated));
                    OnPropertyChanged(nameof(CanActivate));
                    ((RelayCommand)ActivateCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)DeactivateCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsActivated => License.IsActivated;
        public bool CanActivate => !License.IsActivated;

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    ((RelayCommand)ActivateCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)DeactivateCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string InputKey
        {
            get => _inputKey;
            set
            {
                if (SetProperty(ref _inputKey, value))
                {
                    ((RelayCommand)ActivateCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public string DetailsText
        {
            get => _detailsText;
            set => SetProperty(ref _detailsText, value);
        }

        public string HardwareFingerprint => _licenseService.HardwareFingerprint;

        public ICommand ActivateCommand { get; }
        public ICommand DeactivateCommand { get; }
        public ICommand CopyFingerprintCommand { get; }

        private void CopyFingerprint()
        {
            try
            {
                Clipboard.SetText(HardwareFingerprint);
                MessageBox.Show(
                    Translator.GetString("FingerprintCopiedMsg", "تم نسخ بصمة الجهاز إلى الحافظة بنجاح."),
                    Translator.GetString("InfoTitle", "معلومات الترخيص"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch { }
        }

        private void UpdateStatusText()
        {
            if (License.IsActivated)
            {
                StatusText = string.Format(Translator.GetString("LicenseActivatedFormat", "✔ النسخة المفعلة: {0}"), License.Edition);
                string expiry = License.ExpiryDate.HasValue
                    ? $"{Translator.GetString("LicenseExpiresLabel", "الصلاحية: ")}{License.ExpiryDate.Value:yyyy-MM-dd}"
                    : Translator.GetString("LicenseLifetime", "ترخيص احترافي دائم (مدى الحياة)");

                string keyDisplay = License.LicenseKey;
                if (!string.IsNullOrWhiteSpace(keyDisplay) && keyDisplay.Length > 12)
                {
                    keyDisplay = keyDisplay.Substring(0, 10) + "-****-****";
                }

                DetailsText = $"{keyDisplay}  •  {expiry}";
            }
            else
            {
                StatusText = Translator.GetString("LicenseTrial", "❌ نسخة تجريبية غير مفعلة");
                DetailsText = Translator.GetString("LicenseHubServerInfo", "التحقق والتفعيل يتم أونلاين عبر: software.insight-ye.com");
            }
        }

        private async Task LoadLicenseAsync()
        {
            License = await _licenseService.GetCurrentLicenseAsync();
            UpdateStatusText();
        }

        private async Task ActivateAsync()
        {
            if (IsBusy || string.IsNullOrWhiteSpace(InputKey)) return;

            IsBusy = true;
            StatusText = Translator.GetString("LicenseActivating", "جارٍ التحقق والتفعيل عبر الموقع...");

            try
            {
                bool success = await _licenseService.ActivateLicenseAsync(InputKey.Trim());
                if (success)
                {
                    await LoadLicenseAsync();
                    InputKey = string.Empty;
                    MessageBox.Show(
                        Translator.GetString("LicenseSuccessMsg", "🎉 تم تفعيل النسخة الاحترافية من أستوديو الصوت الاحترافي بنجاح عبر الخادم!"),
                        Translator.GetString("LicenseSuccessTitle", "تفعيل الترخيص"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    var errorMsg = _licenseService.LastErrorMessage ?? "Invalid key or rejected by server.";
                    StatusText = Translator.GetString("LicenseInvalidStatus", "❌ فشل التفعيل");
                    MessageBox.Show(
                        string.Format(Translator.GetString("LicenseInvalidMsg", "فشل التفعيل عبر الخادم: {0}"), errorMsg),
                        Translator.GetString("LicenseInvalidTitle", "خطأ في التفعيل"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            finally
            {
                IsBusy = false;
                UpdateStatusText();
            }
        }

        private async Task DeactivateAsync()
        {
            if (IsBusy || !License.IsActivated) return;

            var confirm = MessageBox.Show(
                Translator.GetString("DeactivateConfirmMsg", "هل أنت متأكد من رغبتك في إلغاء تفعيل هذا الجهاز؟ سيعود البرنامج إلى النسخة التجريبية ويمكنك استخدام المفتاح على جهاز آخر."),
                Translator.GetString("DeactivateConfirmTitle", "تأكيد إلغاء التفعيل"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            IsBusy = true;
            try
            {
                await _licenseService.DeactivateLicenseAsync();
                await LoadLicenseAsync();
                MessageBox.Show(
                    Translator.GetString("DeactivateSuccessMsg", "تم إلغاء تفعيل هذا الجهاز بنجاح من الخادم وتحرير مقعد الترخيص."),
                    Translator.GetString("LicenseSuccessTitle", "تفعيل الترخيص"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            finally
            {
                IsBusy = false;
                UpdateStatusText();
            }
        }
    }
}
