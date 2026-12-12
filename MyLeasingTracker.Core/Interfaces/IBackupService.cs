namespace MyLeasingTracker.Core.Interfaces;

public interface IBackupService
{
    string? CreateBackup(string sourcePath);

    IReadOnlyList<string> GetBackups(
        string sourcePath);
}