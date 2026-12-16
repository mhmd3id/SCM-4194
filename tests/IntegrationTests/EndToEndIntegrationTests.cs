using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SeatCapacityService.Grpc;
using Xunit;

namespace IntegrationTests;

public sealed class EndToEndIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string SigningKey = "SCM-4194-SuperSecretSigningKey-2024193-TestOnly!";
    private const string Issuer = "SCM-4194-AuthServer";
    private const string Audience = "SCM-4194-TrainingApi";

    private readonly WebApplicationFactory<Program> _factory;

    public EndToEndIntegrationTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SIGNING_KEY", SigningKey);
        _factory = factory;
    }

    private static string MintToken(string role, int expiresMinutes = 60, string issuer = Issuer, string audience = Audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, $"student-2024193-{role}"),
                new Claim(ClaimTypes.Role, role)
            },
            notBefore: now.AddMinutes(-10),
            expires: now.AddMinutes(expiresMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task JwtSecurity_AndRoleRestrictions_WorkAsExpected()
    {
        var client = _factory.CreateClient();

        var unauth = await client.GetAsync("/api/enrolments/NON-EXISTENT");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");
        var badSig = await client.GetAsync("/api/enrolments/NON-EXISTENT");
        Assert.Equal(HttpStatusCode.Unauthorized, badSig.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MintToken("Admin", expiresMinutes: -5));
        var expired = await client.GetAsync("/api/enrolments/NON-EXISTENT");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MintToken("Admin", issuer: "WrongIssuer"));
        var wrongIss = await client.GetAsync("/api/enrolments/NON-EXISTENT");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongIss.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MintToken("Admin", audience: "WrongAudience"));
        var wrongAud = await client.GetAsync("/api/enrolments/NON-EXISTENT");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongAud.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MintToken("User"));
        var userPut = await client.PutAsJsonAsync("/api/enrolments/ENR-123", new { seats = 2 });
        Assert.Equal(HttpStatusCode.Forbidden, userPut.StatusCode);

        var userDel = await client.DeleteAsync("/api/enrolments/ENR-123");
        Assert.Equal(HttpStatusCode.Forbidden, userDel.StatusCode);
    }
}
