using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using MeowCursor.Guard;
using Windows.Win32;

namespace MeowCursor;

/// <summary>
/// Only one cat can be the pointer. A second start hands its files to the first one and leaves; without files it opens the
/// control panel there.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\MeowCursor.Instance", PipeName = "MeowCursor.Open";
    private const uint AnyProgram = uint.MaxValue;
    private const int AnswerWithinMs = 1500, MostFiles = 50, LongestPath = 32_767, MostBytes = 256 * 1024;
    private static readonly TimeSpan TellWithin = TimeSpan.FromSeconds(3);
    private const PipeOptions Options = PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous;

    /// <summary>The same user can be signed in twice, with a pointer in each session.</summary>
    private static readonly string PipeOfSession = $"{PipeName}.{Process.GetCurrentProcess().SessionId}";

    private readonly Mutex mutex;
    private readonly CancellationTokenSource stop = new();

    public SingleInstance()
    {
        mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        IsFirst = isFirst;
    }

    public bool IsFirst { get; }

    /// <summary>Somebody started the program again, maybe with files. Raised on another thread.</summary>
    public event Action<IReadOnlyList<string>>? Opened;

    public void Listen() => _ = Task.Run(ListenAsync);

    /// <summary>False when the first one does not answer.</summary>
    public static bool Send(IReadOnlyList<string> files)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeOfSession, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(AnswerWithinMs);
            // The user started this copy, so only this one may bring a window to the front. Hand that right over.
            PInvoke.AllowSetForegroundWindow(AnyProgram);
            using var writer = new StreamWriter(pipe);
            foreach (var file in files.Take(MostFiles)) writer.WriteLine(Path.GetFullPath(file));
            return true;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Write("the first copy did not answer", e);
            return false;
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
        mutex.Dispose();
    }

    /// <summary>Any program of this user can connect, so it gets little time and little space.</summary>
    private async Task<IReadOnlyList<string>> ReadAsync(Stream pipe)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        limit.CancelAfter(TellWithin);
        var data = new byte[MostBytes];
        var length = await pipe.ReadAtLeastAsync(data, data.Length, throwOnEndOfStream: false, limit.Token);
        return Encoding.UTF8.GetString(data, 0, length).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Length < LongestPath).Take(MostFiles).ToList();
    }

    private async Task ListenAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(PipeOfSession, PipeDirection.In, 1, PipeTransmissionMode.Byte, Options);
                await pipe.WaitForConnectionAsync(stop.Token);
                Opened?.Invoke(await ReadAsync(pipe));
            }
            catch (OperationCanceledException)
            {
                // Quitting, or somebody connected and never said anything: listen again.
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write("could not listen for a second start", e);
                await Task.Delay(1000);
            }
        }
    }
}
