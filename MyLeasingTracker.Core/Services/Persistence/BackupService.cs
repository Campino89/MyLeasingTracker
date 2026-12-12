using System.Globalization;

using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class BackupService : IBackupService
{
    private readonly string _backupFolder;
    private readonly TimeProvider _timeProvider;
    private readonly int _maxBackups;

    private static readonly object SyncRoot = new();

    public BackupService(
        string backupFolder,
        TimeProvider timeProvider,
        int maxBackups = 10)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            backupFolder);

        ArgumentNullException.ThrowIfNull(
            timeProvider);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maxBackups);

        _backupFolder = Path.GetFullPath(
            backupFolder);

        _timeProvider = timeProvider;
        _maxBackups = maxBackups;
    }

    #region Backup Creation

    public string? CreateBackup(
        string sourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            sourcePath);

        lock (SyncRoot)
        {
            if (!File.Exists(sourcePath))
            {
                return null;
            }

            var directory = GetBackupDirectory(
                sourcePath);

            Directory.CreateDirectory(directory);

            var timestamp = _timeProvider
                .GetUtcNow()
                .ToString(
                    "yyyyMMdd_HHmmss_fffffff",
                    CultureInfo.InvariantCulture);

            var backupPath = Path.Combine(
                directory,
                $"{timestamp}_{Guid.NewGuid():N}.bak");

            var content = File.ReadAllText(
                sourcePath);

            AtomicFileWriter.WriteAllText(
                backupPath,
                content);

            RotateBackups(sourcePath, backupPath);

            return backupPath;
        }
    }

    #endregion

    #region Backup Listing

    public IReadOnlyList<string> GetBackups(
        string sourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            sourcePath);

        lock (SyncRoot)
        {
            var directory = GetBackupDirectory(
                sourcePath);

            if (!Directory.Exists(directory))
            {
                return Array.Empty<string>();
            }

            return Directory
                .EnumerateFiles(directory, "*.bak")
                .OrderByDescending(
                    path => Path.GetFileName(path),
                    StringComparer.Ordinal)
                .ToArray();
        }
    }

    #endregion

    #region Backup Rotation

    private void RotateBackups(
        string sourcePath,
        string currentBackup)
    {
        var backups = GetBackups(sourcePath)
            .Where(path => path != currentBackup)
            .ToArray();

        foreach (var backup in backups.Skip(
                     _maxBackups - 1))
        {
            File.Delete(backup);
        }
    }

    #endregion

    #region Path Management

    private string GetBackupDirectory(
        string sourcePath)
    {
        var fileName = Path.GetFileNameWithoutExtension(
            sourcePath);

        return Path.Combine(
            _backupFolder,
            fileName);
    }

    #endregion
}