using System.ComponentModel.DataAnnotations;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Auth;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class TokenRevocationTests
{
    [Fact]
    public void TokenCarriesHashedStampAndNotTheSecurityStampItself()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "khoa-chi-dung-de-chay-test-0123456789",
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test"
        }).Build();
        var user = new AppUser { Email = "a@example.com", FullName = "A", SecurityStamp = "STAMP-GOC" };

        var (token, _) = new JwtTokenService(config).CreateToken(user, [AppRoles.Customer]);

        var claims = new JsonWebToken(token).Claims.ToList();
        Assert.Equal(TokenRevocation.StampOf("STAMP-GOC"), claims.Single(claim => claim.Type == AppClaimTypes.Stamp).Value);
        Assert.DoesNotContain(claims, claim => claim.Value.Contains("STAMP-GOC"));
    }

    [Fact]
    public void StampChangesWhenSecurityStampChanges()
    {
        Assert.Equal(TokenRevocation.StampOf("a"), TokenRevocation.StampOf("a"));
        Assert.NotEqual(TokenRevocation.StampOf("a"), TokenRevocation.StampOf("b"));
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void LoginRejectsPasswordLongerThanRegistrationAllows(int length, bool valid)
    {
        var request = new LoginRequest { Email = "a@example.com", Password = new string('x', length) };
        Assert.Equal(valid, Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }
}
