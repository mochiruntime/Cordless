namespace Cordless.Infrastructure;

public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private bool _hasHandle;
    private bool _disposed;

    public SingleInstanceGuard(string name = @"Local\Cordless.SingleInstance")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _mutex = new Mutex(false, name);
        try
        {
            _hasHandle = _mutex.WaitOne(TimeSpan.Zero, exitContext: false);
        }
        catch (AbandonedMutexException)
        {
            // Previous instance terminated unexpectedly; we now own the mutex.
            _hasHandle = true;
        }
    }

    public bool IsPrimaryInstance => _hasHandle;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hasHandle)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Ignore if released from a different thread during shutdown.
            }

            _hasHandle = false;
        }

        _mutex.Dispose();
    }
}
