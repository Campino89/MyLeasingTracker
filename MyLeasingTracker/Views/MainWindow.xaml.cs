
using System.Windows;
using System.Windows.Threading;

using MyLeasingTracker.ViewModels;

namespace MyLeasingTracker.Views;

public partial class MainWindow : Window
{
    private readonly TrackerViewModel _vm;
    private readonly DispatcherTimer _timer;

    private DateOnly _lastUtcDay =
        DateOnly.FromDateTime(DateTime.UtcNow);

    public MainWindow(TrackerViewModel viewModel)
    {
        _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();

        DataContext = _vm;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        _timer.Tick += OnTimerTick;

        Loaded += OnWindowLoaded;
        Closed += OnWindowClosed;
    }

    private void OnWindowLoaded(
        object sender,
        RoutedEventArgs e)
    {
        _vm.UpdateApiUsage();

        _timer.Start();
    }

    private void OnTimerTick(
        object? sender,
        EventArgs e)
    {
        var currentUtcDay =
            DateOnly.FromDateTime(DateTime.UtcNow);

        if (currentUtcDay != _lastUtcDay)
        {
            _lastUtcDay = currentUtcDay;

            _vm.UpdateApiUsage();
        }
        else
        {
            _vm.RefreshApiUsageTime();
        }
    }

    private void OnWindowClosed(
        object? sender,
        EventArgs e)
    {
        _timer.Stop();

        _timer.Tick -= OnTimerTick;

        Loaded -= OnWindowLoaded;
        Closed -= OnWindowClosed;
    }

    private void SecretChanged(
        object sender,
        RoutedEventArgs e)
    {
        _vm.Secret = SecretBox.Password;
    }
}
