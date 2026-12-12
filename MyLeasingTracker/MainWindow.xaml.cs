using System.Windows;
namespace MyLeasingTracker;
public partial class MainWindow : Window
{
 readonly TrackerViewModel vm=new();
 public MainWindow(){InitializeComponent(); DataContext=vm;}
 private void SecretChanged(object sender,RoutedEventArgs e){vm.Secret=SecretBox.Password;}
}
