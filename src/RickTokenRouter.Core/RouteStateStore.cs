using System.Text.Json;

namespace RickTokenRouter.Core;

public interface IRouteStateStore
{
    RouteState Load();
    void Save(RouteState state);
}

public sealed class JsonRouteStateStore(string storageDirectory, string? scope = null) : IRouteStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    // scope 用来把不同平台的路由状态分开存。共用一份状态会让分组粘性失效：
    // 切到 anthropic 时读到的「当前分组」是 openai 的，每轮都判定为
    // CurrentRouteInvalid 而强制切换。不传 scope 时保持原来的文件名，
    // CLI 和 Desktop 不受影响。
    private readonly string _path = Path.Combine(
        storageDirectory,
        string.IsNullOrWhiteSpace(scope) ? "route-state.json" : $"route-state-{scope}.json");

    public RouteState Load()
    {
        return File.Exists(_path)
            ? JsonSerializer.Deserialize<RouteState>(File.ReadAllText(_path), JsonOptions) ?? new RouteState()
            : new RouteState();
    }

    public void Save(RouteState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                directory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(state, JsonOptions));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(temporary, _path, overwrite: true);
    }
}

public sealed class ProfileLock : IDisposable
{
    private readonly FileStream _stream;

    private ProfileLock(FileStream stream)
    {
        _stream = stream;
    }

    public static ProfileLock? TryAcquire(string storageDirectory)
    {
        Directory.CreateDirectory(storageDirectory);
        var path = Path.Combine(storageDirectory, "router.lock");
        try
        {
            var stream = new FileStream(
                path,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);
            return new ProfileLock(stream);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        _stream.Dispose();
    }
}
