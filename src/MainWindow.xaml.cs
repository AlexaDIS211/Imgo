using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Imgo.Models;
using Imgo.ViewModels;
using Imgo.Services;

namespace Imgo;

public partial class MainWindow : Window
{
    private const int WmGetMinMaxInfo = 0x0024;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    private const uint MonitorDefaultToNearest = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public int Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Point Reserved;
        public Point MaxSize;
        public Point MaxPosition;
        public Point MinTrackSize;
        public Point MaxTrackSize;
    }
    private const double RowHeight = 36;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        var hwndSource = HwndSource.FromHwnd(helper.Handle);
        hwndSource?.AddHook(WndProc);
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor != IntPtr.Zero)
            {
                var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref monitorInfo))
                {
                    var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                    mmi.MaxPosition.X = monitorInfo.Work.Left;
                    mmi.MaxPosition.Y = monitorInfo.Work.Top;
                    mmi.MaxSize.X = monitorInfo.Work.Right - monitorInfo.Work.Left;
                    mmi.MaxSize.Y = monitorInfo.Work.Bottom - monitorInfo.Work.Top;
                    var source = HwndSource.FromHwnd(hwnd);
                    var dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                    var dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
                    mmi.MinTrackSize.X = (int)(900 * dpiX);
                    mmi.MinTrackSize.Y = (int)(550 * dpiY);
                    Marshal.StructureToPtr(mmi, lParam, true);
                    handled = true;
                }
            }
        }

        return IntPtr.Zero;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is MainViewModel vm)
        {
            vm.OptimizeFiles.CollectionChanged += (_, _) => UpdateFillerRows();
            vm.ConvertFiles.CollectionChanged += (_, _) => UpdateFillerRows();
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.AppMode))
                    UpdateFillerRows();
            };
        }
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop)
            && e.Data.GetData(DataFormats.FileDrop) is string[] files
            && DataContext is MainViewModel vm)
        {
            vm.AddFilesCommand.Execute(files);
        }
    }

    private void OnFileListSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateFillerRows();
    }

    private void RbOptimize_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.AppMode = AppMode.Optimize;
    }

    private void RbConvert_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.AppMode = AppMode.Convert;
    }

    public void InlineFormatSelector_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ComboBox cb)
            return;

        var source = e.OriginalSource as System.Windows.DependencyObject;

        // Don't intercept clicks inside an open dropdown — otherwise selection won't work
        var popup = cb.Template?.FindName("PART_Popup", cb) as System.Windows.Controls.Primitives.Popup;
        if (popup?.IsOpen == true && source != null && IsDescendantOf(popup.Child, source))
            return;

        cb.IsDropDownOpen = !cb.IsDropDownOpen;
        e.Handled = true;
    }

    private static bool IsDescendantOf(DependencyObject? ancestor, DependencyObject descendant)
    {
        for (var current = descendant; current != null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
            if (current == ancestor)
                return true;
        return false;
    }

    private void SettingsComboBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (source is null) return;

        var combo = FindAncestor<ComboBox>(source);
        if (combo is null) return;

        var popup = combo.Template?.FindName("PART_Popup", combo) as System.Windows.Controls.Primitives.Popup;
        if (popup?.IsOpen == true && IsDescendantOf(popup.Child, source))
            return;

        combo.IsDropDownOpen = !combo.IsDropDownOpen;
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        for (var p = System.Windows.Media.VisualTreeHelper.GetParent(current); p != null; p = System.Windows.Media.VisualTreeHelper.GetParent(p))
            if (p is T t) return t;
        return null;
    }

    private void SettingsInput_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            Dispatcher.BeginInvoke(new Action(() => textBox.SelectAll()));
        }
    }

    private void SettingsInput_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is TextBox textBox && !textBox.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            textBox.Focus();
        }
    }

    private void FileRowCancel_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        if (sender is not MenuItem menuItem)
            return;

        var file = menuItem.DataContext as FileItemViewModel;
        AppLogger.Info($"[MainWindow] FileRowCancel_Click | DataContext={file?.FileName ?? "null"}");

        if (file == null)
            return;

        if (vm.CancelFileCommand.CanExecute(file))
        {
            AppLogger.Info($"[MainWindow] Executing CancelFileCommand for: {file.FileName}");
            vm.CancelFileCommand.Execute(file);
        }
        else
        {
            AppLogger.Info($"[MainWindow] CancelFileCommand.CanExecute == false for: {file.FileName}");
        }
    }

    private void FileRowContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu && menu.PlacementTarget is FrameworkElement fe)
            menu.DataContext = fe.DataContext;
    }

    private void UpdateFillerRows()
    {
        if (DataContext is not MainViewModel vm)
            return;

        var viewportHeight = FileListScrollViewer.ActualHeight;
        var totalVisible = (int)System.Math.Ceiling(viewportHeight / RowHeight);
        var fillerCount = System.Math.Max(0, totalVisible - vm.ActiveFiles.Count - 1);
        var startIndex = vm.ActiveFiles.Count + 1;

        FillerRowsPanel.Children.Clear();

        for (var i = 0; i < fillerCount; i++)
        {
            var border = new Border { Height = RowHeight };
            var resourceKey = (startIndex + i) % 2 == 0
                ? "BackgroundTableRowDarkBrush"
                : "BackgroundTableRowLightBrush";
            border.SetResourceReference(BackgroundProperty, resourceKey);
            FillerRowsPanel.Children.Add(border);
        }
    }
}
