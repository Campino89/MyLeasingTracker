using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;

namespace MyLeasingTracker.Views;

public partial class MainWindow
{
    private void EditApiCost_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessBackup()) return;
        var settings = _vm.ApiUsage.Settings;
        var culture = CultureInfo.GetCultureInfo("de-DE");
        var panel = new StackPanel { Margin = new Thickness(16) };
        TextBox Add(string label, decimal value)
        {
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) });
            var box = new TextBox { Text = value.ToString(culture) };
            panel.Children.Add(box);
            return box;
        }
        var price = Add("Geschätzter Preis je Anfrage (€)", settings.EstimatedPricePerRequest);
        var credit = Add("Monatlicher Rabatt (€)", settings.MonthlyCredit);
        var budget = Add("Maximale monatliche Zusatzkosten (€)", settings.MaxMonthlyNetCost);
        panel.Children.Add(new TextBlock { Text = "Änderungen werden erst nach einem Neustart aktiv. Die bisherigen Zähler bleiben erhalten.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,8) });
        var dialog = new Window { Owner = this, Title = "API-Kostenparameter", Width = 420, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel, ResizeMode = ResizeMode.NoResize };
        var save = new Button { Content = "Speichern", IsDefault = true, Padding = new Thickness(8) };
        panel.Children.Add(save);
        save.Click += (_, _) =>
        {
            try
            {
                decimal Parse(TextBox box) => decimal.TryParse(box.Text, NumberStyles.AllowDecimalPoint, culture, out var value) && value >= 0 ? value : throw new ArgumentException("Bitte nichtnegative Zahlen mit Dezimalkomma eingeben.");
                var updated = new ApiUsageSettings { EstimatedPricePerRequest = Parse(price), MonthlyCredit = Parse(credit), MaxMonthlyNetCost = Parse(budget), MaxRequestsPerDay = settings.MaxRequestsPerDay, MaxRequestsPerMonth = settings.MaxRequestsPerMonth, MinimumRefreshInterval = settings.MinimumRefreshInterval };
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyLeasingTracker");
                new ApiCostSettingsStore(folder).Save(updated);
                dialog.DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(dialog, ex.Message, "API-Kostenparameter", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        if (dialog.ShowDialog() == true)
        {
            _vm.Status = "API-Kostenparameter gespeichert. Neustart erforderlich.";
            MessageBox.Show(this, "Bitte die Anwendung neu starten, um die neuen Kostenparameter zu aktivieren.", "API-Kostenparameter");
        }
    }
}
