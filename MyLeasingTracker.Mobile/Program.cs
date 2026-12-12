using MyLeasingTracker.Mobile.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MyLeasingTracker.Mobile;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

builder.Services.AddSingleton<LeasingState>();

builder.Services.AddSingleton<LeasingStorage>();
builder.Services.AddSingleton<MileageService>();

await builder.Build().RunAsync();



