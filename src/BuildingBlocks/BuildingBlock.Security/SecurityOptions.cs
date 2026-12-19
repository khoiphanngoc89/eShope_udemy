namespace BuildingBlock.Security;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";
    public string? Issuer { get; set; }
    public string? Audience { get; set; }
    public string? MetadataAddress { get; set; }
    public string? TestSigningKey { get; set; }
    public bool RequireHttpsMetadata { get; set; } = true;
    public string[] ForwardTo { get; set; } = ["*.svc", "*.svc.cluster.local"];
}
