using System.IO.Pipes;
using MeowCursor.Guard;

namespace MeowCursor;

/// <summary>
/// Only one cat can be the pointer. A second start hands its files to the first one and leaves; without files it opens the
/// control panel there.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\MeowCursor.Instance", PipeName = "MeowCursor.Open";
    private const int AnswerWithinMs = 1500, MostFiles = 50, LongestPath = 32_767;
    private const PipeOptions Options = PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous;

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
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(AnswerWithinMs);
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

    private async Task ListenAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, Options);
                await pipe.WaitForConnectionAsync(stop.Token);
                using var reader = new StreamReader(pipe);
                var files = new List<string>();
                while (files.Count < MostFiles && await reader.ReadLineAsync(stop.Token) is { } line)
                    if (line.Length is > 0 and < LongestPath) files.Add(line);
                Opened?.Invoke(files);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write("could not listen for a second start", e);
                await Task.Delay(1000);
            }
        }
    }
}
