using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace AppHost.Extensions;

public static class SetupHostingExtensions
{
    public static IResourceBuilder<ExecutableResource> AddInitialSetup(
        this IDistributedApplicationBuilder builder,
        VnmDatabaseResources db)
    {
        var setupShell = "/bin/bash";
        if (OperatingSystem.IsWindows())
        {
            var pwshPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "PowerShell",
                "7",
                "pwsh.exe");

            setupShell = File.Exists(pwshPath) ? pwshPath : "powershell";
        }

        // Click Start in Aspire dashboard. This script initializes VNM and VNM_TEST.
        var script = OperatingSystem.IsWindows() ? "setup.ps1" : "setupMac.sh";
        var args = OperatingSystem.IsWindows()
            ? new[] { "-NoProfile", "-NonInteractive", "-File", script, "-Mode", "local", "-SkipIfInitialized" }
            : new[] { script, "-Mode", "local" };
        return builder.AddExecutable(
            "res01-initial-setup",
                setupShell,
                "../../Setup",
                args)
            .WithReference(db.VnmDb)
            .WithEnvironment("CONTAINER_NAME", "vnm-sqlserver")
            .WithEnvironment(context =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    var sqlPassword = builder.Configuration["Parameters:sql-password"]
                        ?? builder.Configuration["SA_PASSWORD"];

                    if (!string.IsNullOrWhiteSpace(sqlPassword))
                    {
                        context.EnvironmentVariables["SA_PASSWORD"] = sqlPassword;
                    }
                }
            })
            .WaitFor(db.SqlServer);
    }
}
