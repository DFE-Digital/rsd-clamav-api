namespace GovUK.Dfe.ClamAV.Models;

public class HealthResponse
{
    public string Status { get; set; } = string.Empty;

    /// <summary>This API's build version (not the ClamAV engine version, which <c>/version</c> gives).</summary>
    public string? Version { get; set; }
}
