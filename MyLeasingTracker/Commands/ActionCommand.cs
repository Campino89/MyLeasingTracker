
using System.Windows.Input;

namespace MyLeasingTracker.Commands;

public sealed class ActionCommand(
    Func<Task> action,
    Func<bool>? canExecute = null) : ICommand
{
    private bool _busy;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        return !_busy &&
               (canExecute?.Invoke() ?? true);
    }

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _busy = true;
        RaiseCanExecuteChanged();

        try
        {
            await action();
        }
        finally
        {
            _busy = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
