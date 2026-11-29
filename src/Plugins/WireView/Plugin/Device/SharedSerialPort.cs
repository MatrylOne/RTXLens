using System.IO.Ports;

namespace RTXLens.Plugins.WireView.Device;

internal sealed class SharedSerialPort(string portName, int baudRate, Parity parity, int dataBits, StopBits stopBits)
    : SerialPort(portName, baudRate, parity, dataBits, stopBits), IWireViewPort
{
    // Windows monitoring tools share USB sensors through this named mutex. Nothing on Linux does, and .NET
    // cannot create it inside a system service, where the port itself is already opened exclusively.
    private readonly Mutex _mutex = OperatingSystem.IsWindows() ? new Mutex(false, "Global\\Access_USB_Sensors") : new Mutex();
    private bool _hasMutex;

    public new bool Open()
    {
        if (_hasMutex)
        {
            return true;
        }

        var acquired = false;
        try
        {
            try
            {
                acquired = _mutex.WaitOne(2000);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
            {
                return false;
            }

            base.Open();
            _hasMutex = true;

            return true;
        }
        catch
        {
            if (acquired)
            {
                _mutex.ReleaseMutex();
            }

            throw;
        }
    }

    public new void Close()
    {
        if (!_hasMutex)
        {
            return;
        }

        // SerialPort.Close calls Dispose; use the base implementation directly to avoid re-entering this override.
        try
        {
            base.Dispose(true);
        }
        finally
        {
            _hasMutex = false;
            _mutex.ReleaseMutex();
        }
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (!disposing)
            {
                return;
            }

            try
            {
                Close();
            }
            finally
            {
                _mutex.Dispose();
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}