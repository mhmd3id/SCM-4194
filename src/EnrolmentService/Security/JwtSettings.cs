namespace EnrolmentService.Security;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "SCM-4194-AuthServer";
    public string Audience { get; set; } = "SCM-4194-TrainingApi";
    public string SigningKey { get; set; } = string.Empty;
}
