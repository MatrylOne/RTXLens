namespace RTXLens.Plugins.Msi.Device;

// No MSI software runs on Linux, and a system service cannot create a named mutex, so the lock stays in-process.
internal sealed class MsiPsuMutex : IDisposable
{
    private readonly Mutex _mutex = new();

    public void Acquire()
    {
        try
        {
            if (!_mutex.WaitOne(2000))
            {
                throw new TimeoutException("MSI PSU mutex was held by another application.");
            }
        }
        catch (AbandonedMutexException)
        {
            // Ownership was transferred to this thread.
        }
    }

    public void Release() => _mutex.ReleaseMutex();

    public void Dispose() => _mutex.Dispose();
}
