using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace MyLeasingTracker.Views;

public partial class MainWindow
{
    private bool CanAccessBackup()
    {
        if (_vm.SaveCommand.CanExecute(null)) return true;
        MessageBox.Show(this, "Bitte warte, bis der laufende Vorgang abgeschlossen ist.",
            "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private void ExportBackup_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessBackup()) return;
        var dialog = new SaveFileDialog
        {
            Title = "Gespeicherte Leasing-Daten sichern",
            Filter = "ZIP-Sicherung (*.zip)|*.zip",
            DefaultExt = ".zip",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"MyLeasingTracker_{DateTime.Now:yyyyMMdd_HHmmss}.zip"
        };
        if (dialog.ShowDialog(this) != true || !CanAccessBackup()) return;
        try
        {
            _archiveService.Export(dialog.FileName);
            _vm.Status = "Datensicherung erstellt.";
            MessageBox.Show(this, "Die gespeicherten Leasing-Daten wurden gesichert.",
                "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowBackupError(ex); }
    }

    private void RestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessBackup()) return;
        var dialog = new OpenFileDialog
        {
            Title = "Datensicherung auswählen",
            Filter = "ZIP-Sicherung (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show(this,
                "Die gespeicherten Leasing-Daten und der Kilometerpreis werden ersetzt. " +
                "Der bisherige Datenbestand wird automatisch gesichert. Nicht gespeicherte Eingaben gehen verloren. Fortfahren?",
                "Wiederherstellung", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes || !CanAccessBackup()) return;
        try { _archiveService.Restore(dialog.FileName); }
        catch (Exception ex)
        {
            ShowBackupError(ex);
            if (ex is AggregateException)
            {
                MessageBox.Show(this, "Der Rollback ist fehlgeschlagen. Die Anwendung wird geschlossen, um weitere Schreibvorgänge zu verhindern.",
                    "Wiederherstellung", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
            return;
        }
        try
        {
            var restored = _createViewModel();
            SecretBox.Clear();
            _vm = restored;
            DataContext = restored;
            _vm.Status = "Datensicherung wiederhergestellt.";
            MessageBox.Show(this, "Die Daten wurden wiederhergestellt und neu geladen.",
                "Wiederherstellung", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowBackupError(ex);
            Close();
        }
    }

    private void OpenBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_backupFolder);
            Process.Start(new ProcessStartInfo(_backupFolder) { UseShellExecute = true });
        }
        catch (Exception ex) { ShowBackupError(ex); }
    }

    private void ShowBackupError(Exception ex)
    {
        _vm.Status = ex.Message;
        MessageBox.Show(this, ex.Message, "Datensicherung – Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
