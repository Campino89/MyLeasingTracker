using System.Net;
using System.Net.Http;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO;
namespace MyLeasingTracker;
public class TeslaClient(string folder)
{
 const string Redirect="http://localhost:8765/callback"; const string Audience="https://fleet-api.prd.eu.vn.cloud.tesla.com"; const string TokenUrl="https://fleet-auth.prd.vn.cloud.tesla.com/oauth2/v3/token";
 static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(30)};
 record Tokens(string access_token,string refresh_token);
 string FilePath(string name)=>Path.Combine(folder,name);
 void Protect(string name,string value)=>File.WriteAllBytes(FilePath(name),ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
 string Unprotect(string name)=>Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath(name)),null,DataProtectionScope.CurrentUser));
 public void StoreSecret(string secret)=>Protect("secret.bin",secret);
 static string Encode(string s)=>Uri.EscapeDataString(s);
 public async Task Login(string clientId)
 {
  if(string.IsNullOrWhiteSpace(clientId))throw new InvalidOperationException("Client ID fehlt.");
  var state=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
  using var listener=new HttpListener(); listener.Prefixes.Add("http://localhost:8765/");listener.Start();
  var url="https://auth.tesla.com/oauth2/v3/authorize?response_type=code&client_id="+Encode(clientId)+"&redirect_uri="+Encode(Redirect)+"&scope="+Encode("openid offline_access vehicle_device_data")+"&state="+state;
  Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
  var ctx=await listener.GetContextAsync().WaitAsync(TimeSpan.FromMinutes(3));
  var code=ctx.Request.QueryString["code"];var valid=ctx.Request.Url?.AbsolutePath=="/callback"&&ctx.Request.QueryString["state"]==state&&!string.IsNullOrEmpty(code);
  var body=Encoding.UTF8.GetBytes(valid?"Anmeldung empfangen. Fenster schliessen.":"Anmeldung fehlgeschlagen.");ctx.Response.StatusCode=valid?200:400;ctx.Response.ContentLength64=body.Length;await ctx.Response.OutputStream.WriteAsync(body);ctx.Response.Close();
  if(!valid)throw new InvalidOperationException("OAuth-Callback ungültig oder verweigert.");
  await Exchange(new(){["grant_type"]="authorization_code",["client_id"]=clientId,["client_secret"]=Unprotect("secret.bin"),["code"]=code!,["redirect_uri"]=Redirect,["audience"]=Audience});
 }
 async Task<Tokens> Exchange(Dictionary<string,string> fields){using var response=await Http.PostAsync(TokenUrl,new FormUrlEncodedContent(fields));if(!response.IsSuccessStatusCode)throw new InvalidOperationException($"Tesla OAuth: HTTP {(int)response.StatusCode}. Registrierung und Zugangsdaten prüfen.");var t=JsonSerializer.Deserialize<Tokens>(await response.Content.ReadAsStringAsync())??throw new InvalidOperationException("Keine Tokens erhalten.");if(string.IsNullOrEmpty(t.refresh_token))throw new InvalidOperationException("Refresh-Token fehlt.");Protect("tokens.bin",JsonSerializer.Serialize(t));return t;}
 async Task<JsonDocument> Get(string path,string token){using var req=new HttpRequestMessage(HttpMethod.Get,Audience+path);req.Headers.Authorization=new("Bearer",token);using var response=await Http.SendAsync(req);if(!response.IsSuccessStatusCode)throw new InvalidOperationException($"Tesla API: HTTP {(int)response.StatusCode}. Fahrzeug eventuell offline oder Partnerregistrierung fehlt.");return JsonDocument.Parse(await response.Content.ReadAsStringAsync());}
 public async Task<(double Km,int Battery)> Read(string clientId,string vehicleId){var old=JsonSerializer.Deserialize<Tokens>(Unprotect("tokens.bin"))!;var t=await Exchange(new(){["grant_type"]="refresh_token",["client_id"]=clientId,["refresh_token"]=old.refresh_token});if(string.IsNullOrWhiteSpace(vehicleId)){using var list=await Get("/api/1/vehicles",t.access_token);var vehicles=list.RootElement.GetProperty("response");if(vehicles.GetArrayLength()!=1)throw new InvalidOperationException("Bitte Fahrzeug-ID angeben (kein oder mehrere Fahrzeuge).");vehicleId=vehicles[0].GetProperty("id").ToString();}using var doc=await Get("/api/1/vehicles/"+Encode(vehicleId)+"/vehicle_data?endpoints=vehicle_state%3Bcharge_state",t.access_token);var r=doc.RootElement.GetProperty("response");return(r.GetProperty("vehicle_state").GetProperty("odometer").GetDouble()*1.609344,r.GetProperty("charge_state").GetProperty("battery_level").GetInt32());}
}
