using System.Collections.Concurrent;
using System.Runtime.Versioning;
using RTXLens.Tests.Infrastructure;
using RTXLens.WarningUI;

namespace RTXLens.UI.Tests.Platform;

[SupportedOSPlatform("linux")]
internal static class LinuxLocalChannelTests
{
    public static void Run(TestRunner runner)
    {
        runner.Run(SecondClaimReturnsNull);
        runner.Run(DeliversCommandToListener);
        runner.Run(DeliversCommandSentBeforeListen);
        runner.Run(ThrowingHandlerDoesNotStopLaterCommands);
        runner.Run(ReclaimsAfterDispose);
    }

    // Unique names keep these channels apart from a running application's channels.
    private static string UniqueName() => "test-" + Guid.NewGuid().ToString("N");

    private static LinuxLocalChannel Claim(string name) =>
        LinuxLocalChannel.TryClaim(name) ?? throw new InvalidOperationException("The first claim should succeed.");

    private static void WaitFor(Func<bool> condition, string message)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            TestAssert.True(DateTime.UtcNow < deadline, message);
            Thread.Sleep(10);
        }
    }

    private static void SecondClaimReturnsNull()
    {
        var name = UniqueName();
        using var first = Claim(name);
        using var second = LinuxLocalChannel.TryClaim(name);

        TestAssert.True(second is null, "A second claim on the same name should be refused.");
    }

    private static void DeliversCommandToListener()
    {
        var name = UniqueName();
        using var channel = Claim(name);
        var commands = new ConcurrentQueue<string>();
        channel.Listen(commands.Enqueue);

        TestAssert.True(LinuxLocalChannel.TrySend(name, "show"), "The command should reach the listening socket.");
        WaitFor(() => commands.Contains("show"), "The listener should receive the command.");
    }

    private static void DeliversCommandSentBeforeListen()
    {
        var name = UniqueName();
        using var channel = Claim(name);
        TestAssert.True(LinuxLocalChannel.TrySend(name, "early"), "The command should be accepted before a handler exists.");
        Thread.Sleep(200);

        var commands = new ConcurrentQueue<string>();
        channel.Listen(commands.Enqueue);

        WaitFor(() => commands.Contains("early"), "The command sent before Listen should be delivered when Listen attaches.");
    }

    private static void ThrowingHandlerDoesNotStopLaterCommands()
    {
        var name = UniqueName();
        using var channel = Claim(name);
        var commands = new ConcurrentQueue<string>();
        channel.Listen(command =>
        {
            commands.Enqueue(command);
            if (command == "boom")
            {
                throw new InvalidOperationException("Handler failure.");
            }
        });

        TestAssert.True(LinuxLocalChannel.TrySend(name, "boom"), "The failing command should be sent.");
        TestAssert.True(LinuxLocalChannel.TrySend(name, "after"), "The command after the failure should be sent.");
        WaitFor(() => commands.Contains("after"), "A handler exception should not end the listen loop.");
    }

    private static void ReclaimsAfterDispose()
    {
        var name = UniqueName();
        Claim(name).Dispose();

        using var reclaimed = LinuxLocalChannel.TryClaim(name);
        TestAssert.True(reclaimed is not null, "The name should be claimable again after Dispose.");
    }
}
