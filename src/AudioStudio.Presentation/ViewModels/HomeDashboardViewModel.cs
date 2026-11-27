using System.Windows;
using System.Windows.Input;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public class HomeDashboardViewModel : ViewModelBase
    {
        private readonly MainViewModel _mainVM;

        public HomeDashboardViewModel(MainViewModel mainVM)
        {
            _mainVM = mainVM;
            OpenToolCommand = new RelayCommand(ExecuteOpenTool);
        }

        public ICommand OpenToolCommand { get; }

        private void ExecuteOpenTool(object? param)
        {
            if (param is not string target)
                return;

            switch (target)
            {
                case "Dashboard":
                case "Converter":
                case "Settings":
                case "About":
                case "SpatialAudio":
                case "Enhancement":
                case "Trim":
                case "Merge":
                    _mainVM.NavigateCommand.Execute(target);
                    break;
                case "CoverArt":
                    _mainVM.NavigateCommand.Execute("CoverArt");
                    break;
                case "Metadata":
                    _mainVM.NavigateCommand.Execute("Metadata");
                    break;
                default:
                    _mainVM.NavigateCommand.Execute("Home");
                    break;
            }
        }

    }
}
