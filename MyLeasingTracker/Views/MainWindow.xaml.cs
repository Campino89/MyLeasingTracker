
using System.Windows;
using System.Windows.Threading;

using MyLeasingTracker.ViewModels;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Views;

public partial class MainWindow : Window
{
    private TrackerViewModel _vm;
    private readonly IBackupArchiveService _archiveService;
    private readonly Func<TrackerViewModel> _createViewModel;
    private readonly string _backupFolder;
    private readonly DispatcherTimer _timer;

    private DateOnly _lastUtcDay =
        DateOnly.FromDateTime(DateTime.UtcNow);

    public MainWindow(TrackerViewModel viewModel, IBackupArchiveService archiveService,
        Func<TrackerViewModel> createViewModel, string backupFolder)
    {
        _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _archiveService = archiveService ?? throw new ArgumentNullException(nameof(archiveService));
        _createViewModel = createViewModel ?? throw new ArgumentNullException(nameof(createViewModel));
        _backupFolder = backupFolder;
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
