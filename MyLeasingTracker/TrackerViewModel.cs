using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.IO;
using System.Windows.Input;
using System.Globalization;
namespace MyLeasingTracker;
public sealed class ActionCommand(Func<Task> action):ICommand
{
 bool busy; public event EventHandler? CanExecuteChanged; public bool CanExecute(object? p)=>!busy;
 public async void Execute(object? p){if(busy)return;busy=true;CanExecuteChanged?.Invoke(this,EventArgs.Empty);try{await action();}finally{busy=false;CanExecuteChanged?.Invoke(this,EventArgs.Empty);}}
}
public class Settings { public string Start{get;set;}="2026-03-24"; public int Months{get;set;}=48; public double Annual{get;set;}=15000; public double Initial{get;set;}=0; public string ClientId{get;set;}=""; public string VehicleId{get;set;}=""; public List<Reading> History{get;set;}=new(); }
public class TrackerViewModel:INotifyPropertyChanged
{
 static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MyLeasingTracker");
 readonly string path=Path.Combine(Folder,"settings.json"); readonly Settings data; readonly TeslaClient api=new(Folder); bool syncing;
 public event PropertyChangedEventHandler? PropertyChanged; void Notify([CallerMemberName]string? n=null)=>PropertyChanged?.Invoke(this,new(n));
 public string Start{get=>data.Start;set=>data.Start=value;} public int Months{get=>data.Months;set=>data.Months=value;} public double Annual{get=>data.Annual;set=>data.Annual=value;} public double Initial{get=>data.Initial;set=>data.Initial=value;} public string ClientId{get=>data.ClientId;set=>data.ClientId=value;} public string VehicleId{get=>data.VehicleId;set=>data.VehicleId=value;} public string Secret{get;set;}="";
 double km; public double Km{get=>km;set{km=value;Notify();}} string date=DateTime.Today.ToString("yyyy-MM-dd"); public string Date{get=>date;set{date=value;Notify();}}
 string summary="Noch keine Messung gespeichert."; public string Summary{get=>summary;set{summary=value;Notify();}} string status="Manueller Modus"; public string Status{get=>status;set{status=value;Notify();}}
 public ObservableCollection<Reading> History{get;} public ICommand SaveCommand{get;} public ICommand LoginCommand{get;} public ICommand RefreshCommand{get;} public ICommand SettingsCommand{get;}
 public TrackerViewModel(){Directory.CreateDirectory(Folder);try{data=File.Exists(path)?JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))??new():new();}catch{data=new();Status="Einstellungen konnten nicht geladen werden.";} History=new(data.History.OrderByDescending(x=>x.Date));if(History.FirstOrDefault() is {} r){Km=r.Km;Date=r.Date.ToString("yyyy-MM-dd");Try(Calculate);} SaveCommand=new ActionCommand(()=>Run(()=>{Calculate();var d=Parse(Date);History.Insert(0,new(d,Km));Persist();Status="Messung gespeichert.";}));SettingsCommand=new ActionCommand(()=>Run(()=>{if(!string.IsNullOrWhiteSpace(Secret))api.StoreSecret(Secret);Persist();Status="Einstellungen gespeichert.";}));LoginCommand=new ActionCommand(()=>Sync(async()=>{if(!string.IsNullOrWhiteSpace(Secret))api.StoreSecret(Secret);await api.Login(ClientId);Persist();Status="Tesla-Anmeldung erfolgreich.";}));RefreshCommand=new ActionCommand(()=>Sync(async()=>{var r=await api.Read(ClientId,VehicleId);Km=r.Km;Date=DateTime.Today.ToString("yyyy-MM-dd");Calculate();History.Insert(0,new(DateTime.Today,Km));Persist();Status=$"Tesla aktualisiert · Akku {r.Battery}%";}));}
 static DateTime Parse(string s)=>DateTime.ParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture);
 void Calculate(){var r=Lease.Calculate(Parse(Start),Months,Annual,Initial,Km,Parse(Date));Summary=$"Soll: {r.Target:N0} km   |   Ist: {Km-Initial:N0} km\nAbweichung: {Km-Initial-r.Target:N0} km\nRestbudget: {r.Remaining:N0} km\nPrognose: {r.Forecast:N0} km   |   Monatlich verfügbar: {r.Monthly:N0} km";}
 void Persist(){data.History=History.ToList();File.WriteAllText(path,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));}
 void Try(Action a){try{a();}catch(Exception e){Status=e.Message;}} Task Run(Action a){Try(a);return Task.CompletedTask;}
 async Task Sync(Func<Task> a){if(syncing)return;syncing=true;try{Status="Bitte warten …";await a();}catch(Exception e){Status=e.Message;}finally{syncing=false;}}
}
