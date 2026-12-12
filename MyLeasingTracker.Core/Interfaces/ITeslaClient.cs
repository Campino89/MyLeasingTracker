using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;
namespace MyLeasingTracker.Core.Interfaces;
public interface ITeslaClient
{
    ApiUsageSettings UsageSettings { get; }
    void StoreSecret(string secret);
    bool HasStoredAuthorization();
    void Disconnect();
    Task Login(string clientId);
    Task<(double Km, int Battery)> Read(string clientId, string vehicleId);
    ApiUsageState GetApiUsage();
}
