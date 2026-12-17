namespace GovUK.Dfe.ClamAV.Models;

public class HealthResponse
{
    public string Status { get; set; } = string.Empty;

    /// <summary>This API's build version (not the ClamAV engine version, which <c>/version</c> gives).</summary>
    public string? Version { get; set; }

    /// <summary>
    /// The virus definitions clamd is using, so monitoring can warn when they stop updating.
    /// Left out when clamd did not answer in time.
    /// </summary>
    public VirusDefinitions? Definitions { get; set; }
}

public class VirusDefinitions
{
    /// <summary>The ClamAV engine version, for example <c>1.4.1</c>.</summary>
    public string? EngineVersion { get; set; }

    /// <summary>The definitions database version, for example <c>27500</c>.</summary>
    public string? SignatureVersion { get; set; }

    /// <summary>When those definitions were published (clamd reports it in UTC).</summary>
    public DateTimeOffset? SignatureDate { get; set; }
}
