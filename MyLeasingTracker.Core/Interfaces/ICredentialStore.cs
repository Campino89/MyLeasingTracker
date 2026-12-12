namespace MyLeasingTracker.Core.Interfaces;

public interface ICredentialStore
{
    void Write(string name, string value);
    string Read(string name);
    void Delete(string name);
}
