namespace RTXLens.App.Platform.Tray;

internal interface ITray : IDisposable
{
    bool IsAvailable { get; }
}
