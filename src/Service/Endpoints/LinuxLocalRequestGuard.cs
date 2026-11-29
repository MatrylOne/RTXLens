using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace RTXLens.Service.Endpoints;

// The Linux service has no browser client, so any request carrying browser markers is
// treated as a page on the user's machine trying to reach the loopback API.
internal static class LinuxLocalRequestGuard
{
    public static void UseLinuxLocalRequestGuard(this IApplicationBuilder app)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        app.UseLocalClientGuard();
    }

    internal static void UseLocalClientGuard(this IApplicationBuilder app)
    {
        app.Use((context, next) =>
        {
            if (ServiceLogEndpoints.IsLocalClient(context))
            {
                return next(context);
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        });
    }
}
