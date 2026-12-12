using System.IO;
using System.Security.Cryptography;
using System.Text;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Infrastructure;

public sealed class WindowsCredentialStore(string folder) : ICredentialStore
{
    private string FilePath(string name) => Path.Combine(folder, name);

    public void Write(string name, string value)
    {
        Directory.CreateDirectory(folder);
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FilePath(name), bytes);
    }

    public string Read(string name)
    {
        var path = FilePath(name);
        if (!File.Exists(path))
            throw new InvalidOperationException("Keine gespeicherten Tesla-Zugangsdaten vorhanden.");
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
    }

    public void Delete(string name) => File.Delete(FilePath(name));
}
