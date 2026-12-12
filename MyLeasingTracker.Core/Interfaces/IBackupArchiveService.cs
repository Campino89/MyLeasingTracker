namespace MyLeasingTracker.Core.Interfaces;

public interface IBackupArchiveService
{
    void Export(string archivePath);
    void Restore(string archivePath);
}
