using System.Linq;
using System.Windows.Controls;
using AudioStudio.Presentation.ViewModels;

namespace AudioStudio.Presentation.Views
{
    public partial class AudioRepairView : UserControl
    {
        public AudioRepairView()
        {
            InitializeComponent();
            DataContextChanged += AudioRepairView_DataContextChanged;
        }

        private void AudioRepairView_DataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is AudioRepairViewModel oldVm)
            {
                oldVm.SelectionCleared -= Vm_SelectionCleared;
            }
            if (e.NewValue is AudioRepairViewModel newVm)
            {
                newVm.SelectionCleared += Vm_SelectionCleared;
            }
        }

        private void Vm_SelectionCleared(object? sender, System.EventArgs e)
        {
            FileDropZone.Reset();
        }

        private void FileDropZone_FilesSelected(object sender, string[] files)
        {
            if (DataContext is AudioRepairViewModel vm)
            {
                vm.AddFiles(files);
                FileDropZone.SetFilesDisplay(vm.InputFiles.ToArray());
            }
        }

        private void FileDropZone_FileCleared(object? sender, System.EventArgs e)
        {
            if (DataContext is AudioRepairViewModel vm)
            {
                vm.ClearSelectionCommand.Execute(null);
            }
        }
    }
}
