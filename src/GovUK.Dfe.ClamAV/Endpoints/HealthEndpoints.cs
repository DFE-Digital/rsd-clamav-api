using System.Reflection;
using GovUK.Dfe.ClamAV.Models;
using GovUK.Dfe.ClamAV.Services;

namespace GovUK.Dfe.ClamAV.Endpoints;

public static class HealthEndpoints
{
    private static readonly string? ApiVersion =
        typeof(HealthEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0];

    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // Open for container probes and monitoring (the Docker HEALTHCHECK, the FlexForms Ledger). Keep it cheap and
        // always 200: it never touches Redis, and the clamd definitions read is cached, time-limited and optional,
        // so a Redis or clamd blip never restarts the container through this probe.
        app.MapGet("/healthz", async (IVirusDefinitionsReader definitions, CancellationToken cancellationToken) =>
                Results.Ok(new HealthResponse
                {
                    Status = "ok",
                    Version = ApiVersion,
                    Definitions = await definitions.GetAsync(cancellationToken),
                }))
            .WithTags("Health")
            .Produces<HealthResponse>(200)
            .WithName("HealthCheck")
            .WithDescription("Basic health check endpoint (No Auth Required). Returns the API's build version and, when clamd answers, its virus definitions.")
            .AllowAnonymous();

        app.MapGet("/version", async (IClamAvInfoService clam) =>
        {
            var version = await clam.GetVersionAsync();
            return Results.Ok(new VersionResponse { ClamAvVersion = version });
        })
        .RequireAuthorization("CanRead")
        .WithTags("Health")
        .Produces<VersionResponse>(200)
        .WithName("GetVersion")
        .WithDescription("Get ClamAV version information");
    }
}

