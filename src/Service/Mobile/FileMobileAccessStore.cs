using System.Security.Cryptography;
using System.Text.Json;
using RTXLens.Contracts.Mobile;

namespace RTXLens.Service.Mobile;

/// <summary>
/// Linux store. There is no machine key equivalent to DPAPI, so the state is protected by file ownership:
/// only the service account can read it.
/// </summary>
internal sealed class FileMobileAccessStore(string path) : IMobileAccessStore
{
    public MobileAccessData Load()
    {
        if (!File.Exists(path))
        {
            return MobileAccessData.Empty;
        }

        var contents = File.ReadAllBytes(path);
        try
        {
            return MobileAccessData.Parse(contents);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(contents);
        }
    }

    public void Save(MobileAccessData data)
    {
        var contents = JsonSerializer.SerializeToUtf8Bytes(data);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (var stream = new FileStream(temporary, options))
            {
                stream.Write(contents);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(contents);
            File.Delete(temporary);
        }
    }
}
