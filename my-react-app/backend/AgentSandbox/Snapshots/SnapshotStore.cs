using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AgentSandbox.Snapshots;

public sealed class SnapshotStore(string directory)
{
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public async Task<string> WriteAsync(
        string kind,
        object value,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(kind) ||
            kind.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
            throw new ArgumentException("Snapshot kind must use letters, digits or hyphens.", nameof(kind));
        Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(value, _options);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
        var path = Path.Combine(directory, $"{kind}-{hash}.json");
        if (!File.Exists(path))
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temp, json, cancellationToken);
            try
            {
                File.Move(temp, path, overwrite: false);
            }
            catch (IOException) when (File.Exists(path))
            {
                File.Delete(temp);
            }
        }
        return hash;
    }
}
