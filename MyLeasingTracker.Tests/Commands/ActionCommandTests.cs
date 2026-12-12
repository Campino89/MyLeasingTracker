
using NUnit.Framework;

using MyLeasingTracker.Commands;

namespace MyLeasingTracker.Tests.Commands;

[TestFixture]
public class ActionCommandTests
{
    [Test]
    public void CanExecute_OhnePraedikat_LiefertTrue()
    {
        var command = new ActionCommand(
            () => Task.CompletedTask);

        Assert.That(command.CanExecute(null), Is.True);
    }

    [Test]
    public void CanExecute_PraedikatErlaubtAusfuehrung_LiefertTrue()
    {
        var command = new ActionCommand(
            () => Task.CompletedTask,
            () => true);

        Assert.That(command.CanExecute(null), Is.True);
    }

    [Test]
    public void CanExecute_PraedikatVerweigertAusfuehrung_LiefertFalse()
    {
        var command = new ActionCommand(
            () => Task.CompletedTask,
            () => false);

        Assert.That(command.CanExecute(null), Is.False);
    }

    [Test]
    public void CanExecute_PraedikatAendertSich_WirdNeuAusgewertet()
    {
        var allowed = false;

        var command = new ActionCommand(
            () => Task.CompletedTask,
            () => allowed);

        Assert.That(command.CanExecute(null), Is.False);

        allowed = true;

        Assert.That(command.CanExecute(null), Is.True);
    }

    [Test]
    public void Execute_PraedikatVerweigertAusfuehrung_AktionWirdNichtAusgefuehrt()
    {
        var executed = false;

        var command = new ActionCommand(
            () =>
            {
                executed = true;
                return Task.CompletedTask;
            },
            () => false);

        command.Execute(null);

        Assert.That(executed, Is.False);
    }

    [Test]
    public void Execute_PraedikatErlaubtAusfuehrung_AktionWirdAusgefuehrt()
    {
        var executed = false;

        var command = new ActionCommand(
            () =>
            {
                executed = true;
                return Task.CompletedTask;
            },
            () => true);

        command.Execute(null);

        Assert.That(executed, Is.True);
    }

    [Test]
    public void Execute_AktionLaeuft_CanExecuteLiefertFalse()
    {
        var completion = new TaskCompletionSource<bool>();

        var command = new ActionCommand(
            () => completion.Task);

        command.Execute(null);

        try
        {
            Assert.That(command.CanExecute(null), Is.False);
        }
        finally
        {
            completion.TrySetResult(true);
        }
    }

    [Test]
    public void Execute_AktionAbgeschlossen_CanExecuteLiefertTrue()
    {
        var command = new ActionCommand(
            () => Task.CompletedTask);

        command.Execute(null);

        Assert.That(command.CanExecute(null), Is.True);
    }

    [Test]
    public void RaiseCanExecuteChanged_EventWirdAusgeloest()
    {
        var eventCount = 0;

        var command = new ActionCommand(
            () => Task.CompletedTask);

        command.CanExecuteChanged +=
            (_, _) => eventCount++;

        command.RaiseCanExecuteChanged();

        Assert.That(eventCount, Is.EqualTo(1));
    }

    [Test]
    public void Execute_AktionErfolgreich_EventWirdZweimalAusgeloest()
    {
        var eventCount = 0;

        var command = new ActionCommand(
            () => Task.CompletedTask);

        command.CanExecuteChanged +=
            (_, _) => eventCount++;

        command.Execute(null);

        Assert.That(eventCount, Is.EqualTo(2));
    }
}
