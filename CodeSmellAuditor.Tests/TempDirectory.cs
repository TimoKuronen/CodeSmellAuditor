using System.Text;

namespace CodeSmellAuditor.Tests;

/// <summary>
/// A uniquely named folder under the system temp path, deleted with its contents on dispose.
/// </summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory(string prefix = "codesmell-")
    {
        Root = Directory.CreateTempSubdirectory(prefix).FullName;
    }

    public string Root { get; }

    public string File(string name) => Path.Combine(Root, name);

    public string CreateFolder(string name) => Directory.CreateDirectory(File(name)).FullName;

    public string Write(string name, string content, Encoding? encoding = null)
    {
        string path = File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
