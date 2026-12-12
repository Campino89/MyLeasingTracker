# MyLeasingTracker
Windows WPF / .NET 10. Open MyLeasingTracker.slnx in Visual Studio 2026. Restore NuGet, select MyLeasingTracker as startup project and press F5.

Manual mode: enter actual delivery odometer, current reading and measurement date, then calculate/save. Defaults: 24 March 2026, 48 months, 15,000 km/year; delivery odometer defaults to zero and must be verified. Local JSON history in %LOCALAPPDATA%/MyLeasingTracker. No database server.

Tesla: developer app must be approved and partner registration completed separately, including hosted public key if required. Register exact redirect http://localhost:8765/callback. Enter Client ID and Client Secret locally, save, connect, then refresh manually. EU endpoint; no wake command. Live integration is experimental and untested; no billing limit enforced in this version. Set a limit in Tesla portal before use. Tokens and secret stored using Windows DPAPI. Do not commit credentials. HTTP listener may require a Windows URL reservation. No automatic polling. API odometer in miles converted to km.

Tests: dotnet test MyLeasingTracker.Tests
Publish: dotnet publish MyLeasingTracker -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

Not compiled or run in the creation environment (no .NET SDK or Windows WPF runtime).
