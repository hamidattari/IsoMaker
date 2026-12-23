using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace IsoMaker;

/// <summary>
/// Keeps IsoMaker to one window. Explorer runs the context-menu command once per selected item,
/// so each later process sends its paths to the first process over a named pipe and exits.
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\IsoMaker.Instance";
    private const string PipeName = "IsoMaker.Pipe";
    private static Mutex? _mutex;

    /// <summary>True for the process that owns the window; false for a process that should forward.</summary>
    public static bool IsFirstInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        return createdNew;
    }

    /// <summary>Listens in the background for paths sent by other processes.</summary>
    public static void StartServer(Action<string[]> onPaths)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.None);
                    server.WaitForConnection();
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var text = reader.ReadToEnd();
                    var paths = JsonSerializer.Deserialize<string[]>(text);
                    if (paths is { Length: > 0 }) onPaths(paths);
                }
                catch
                {
                    Thread.Sleep(100);
                }
            }
        })
        {
            IsBackground = true,
            Name = "IsoMaker pipe listener",
        };
        thread.Start();
    }

    /// <summary>Sends paths to the first instance. Returns false if no instance accepted them.</summary>
    public static bool TrySend(string[] paths)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(3000);
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(paths));
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
