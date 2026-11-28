using System.Collections.Concurrent;
using System.Runtime.Versioning;

namespace AudioSwitcher.Core.Windows;

[SupportedOSPlatform("windows")]
internal sealed class ComThread : IDisposable
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(2);

    private readonly BlockingCollection<Action> _workItems = [];
    private readonly Thread _thread;

    public ComThread(string name)
    {
        _thread = new Thread(ProcessWorkItems) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public T Invoke<T>(Func<T> work)
    {
        if (Thread.CurrentThread == _thread)
        {
            return work();
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _workItems.Add(() =>
        {
            if (completion.Task.IsCompleted)
            {
                return;
            }

            try
            {
                completion.TrySetResult(work());
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        var finished = ((IAsyncResult)completion.Task).AsyncWaitHandle.WaitOne(CallTimeout);
        if (!finished && completion.TrySetCanceled())
        {
            throw new AudioEndpointException($"The Windows audio service did not respond within {CallTimeout.TotalSeconds} seconds.");
        }

        return completion.Task.GetAwaiter().GetResult();
    }

    public void Invoke(Action work) => Invoke(() =>
    {
        work();
        return true;
    });

    public void Dispose()
    {
        _workItems.CompleteAdding();
        if (_thread.Join(ShutdownTimeout))
        {
            _workItems.Dispose();
        }
    }

    private void ProcessWorkItems()
    {
        foreach (var workItem in _workItems.GetConsumingEnumerable())
        {
            workItem();
        }
    }
}
