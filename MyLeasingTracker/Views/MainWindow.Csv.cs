using System.Windows;
using Microsoft.Win32;

namespace MyLeasingTracker.Views;

public partial class MainWindow
{
    private void ExportMileage_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessBackup()) return;
        var dialog = new SaveFileDialog
        {
            Title = "Kilometerhistorie exportieren",
            Filter = "CSV-Datei (*.csv)|*.csv", DefaultExt = ".csv",
            AddExtension = true, OverwritePrompt = true,
            FileName = $"Kilometerhistorie_{DateTime.Now:yyyyMMdd}.csv"
        };
        if (dialog.ShowDialog(this) != true || !CanAccessBackup()) return;
        try
        {
            _vm.ExportMileage(dialog.FileName);
            _vm.Status = "Kilometerhistorie exportiert.";
        }
        catch (Exception ex) { ShowCsvError(ex); }
    }

    private void ImportMileage_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessBackup()) return;
        var dialog = new OpenFileDialog
        {
            Title = "Kilometerhistorie importieren",
            Filter = "CSV-Datei (*.csv)|*.csv", CheckFileExists = true, Multiselect = false
        };
        if (dialog.ShowDialog(this) != true || !CanAccessBackup()) return;
        try
        {
            var preview = _vm.PreviewMileageImport(dialog.FileName);
            var summary = $"Neue Messungen: {preview.NewReadings.Count}\nÜbersprungene Duplikate: {preview.DuplicateCount}";
            if (preview.NewReadings.Count == 0)
            {
                MessageBox.Show(this, summary, "CSV-Import", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var sample = string.Join("\n", preview.NewReadings.Take(8).Select(r => $"{r.Date:dd.MM.yyyy}: {r.Km:N3} km"));
            if (preview.NewReadings.Count > 8) sample += "\n…";
            if (MessageBox.Show(this, summary + "\n\n" + sample + "\n\nMessungen importieren? Aktuelle Leasing-Eingaben werden mitgespeichert.",
                "CSV-Import – Vorschau", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes || !CanAccessBackup()) return;
            var count = _vm.ImportMileage(preview);
            MessageBox.Show(this, $"{count} Messungen importiert.", "CSV-Import", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowCsvError(ex); }
    }

    private void ShowCsvError(Exception ex)
    {
        _vm.Status = ex.Message;
        MessageBox.Show(this, ex.Message, "CSV – Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
