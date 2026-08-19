using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CanAssistant.ViewModels;

namespace CanAssistant;

public partial class MainWindow : Window
{
    private MainViewModel? _vm;
    private bool _scrollQueued;

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            _vm = new MainViewModel();
            DataContext = _vm;
            _vm.Frames.CollectionChanged += Frames_CollectionChanged;
            Loaded += (_, _) => _vm.OnUiLoaded();
        }
        catch (Exception ex)
        {
            App.Log("MainWindow", ex);
            MessageBox.Show(ex.ToString(), "窗口初始化失败", MessageBoxButton.OK, MessageBoxImage.Error);
            throw;
        }
    }

    private MainViewModel Vm => _vm ?? throw new InvalidOperationException("ViewModel 未初始化。");

    private void Frames_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_vm is null || !_vm.AutoScroll || _scrollQueued || FrameGrid.Items.Count == 0)
            return;
        _scrollQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _scrollQueued = false;
            if (_vm.AutoScroll && FrameGrid.Items.Count > 0)
                FrameGrid.ScrollIntoView(FrameGrid.Items[^1]);
        }, DispatcherPriority.Background);
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_vm is null)
            return;
        _vm.Frames.CollectionChanged -= Frames_CollectionChanged;
        _vm.SaveConfig();
        _vm.Dispose();
    }

    private void QuickData_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Vm.SendQuickCommand.CanExecute(null))
        {
            Vm.SendQuickCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void PresetGrid_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Vm.SendPresetCommand.CanExecute(Vm.SelectedCommand))
            Vm.SendPresetCommand.Execute(Vm.SelectedCommand);
    }

    private void FrameGrid_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Vm.SelectedFrame is null)
            return;
        Vm.QuickIdHex = Vm.SelectedFrame.IsExtended
            ? Vm.SelectedFrame.Id.ToString("X8")
            : Vm.SelectedFrame.Id.ToString("X3");
        Vm.QuickExtended = Vm.SelectedFrame.IsExtended;
        Vm.QuickRemote = Vm.SelectedFrame.IsRemote;
        Vm.QuickDataHex = Vm.SelectedFrame.DataText == "远程帧" ? string.Empty : Vm.SelectedFrame.DataText;
    }
}
