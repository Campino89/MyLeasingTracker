using MyLeasingTracker.Configuration;
namespace MyLeasingTracker.Core.Interfaces;
public interface ISettingsRepository
{
    Settings Load();
    void Save(Settings settings);
}
