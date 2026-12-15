using System.Security.Claims;
using DiplomaFit.Model.Dto.Auth;
using DiplomaFit.Model.Entities;
using FitAppBackend.Api.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DiplomaFit.Tests;

public class AuthTests : DatabaseTests
{
    private AuthController auth = null!;
    private const string Password = "Example-1234!";

    [SetUp]
    public void CreateController()
    {
        var config = new ConfigurationManager { ["Jwt:Key"] = Guid.NewGuid().ToString("N") };
        auth = new AuthController(Db, config);
    }

    private async Task<AuthResponseDto> Register()
    {
        var result = await auth.Register(new()
        {
            Name = " Anna ", Email = " Anna@example.org ", Password = Password, Age = 25
        });
        return (AuthResponseDto)((OkObjectResult)result).Value!;
    }

    [Test]
    public async Task Register_NormalizesProfileAndStoresVerifiableHash()
    {
        var response = await Register();
        var user = Db.Users.AsNoTracking().Single();
        Assert.That(response.UserId, Is.EqualTo(user.Id));
        Assert.That(user.Name, Is.EqualTo("Anna"));
        Assert.That(user.Email, Is.EqualTo("anna@example.org"));
        Assert.That(new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash!, Password),
            Is.EqualTo(PasswordVerificationResult.Success));
    }

    [Test]
    public async Task Register_DuplicateEmailIgnoresCaseAndSpaces()
    {
        AddUsers("Anna");
        var result = await auth.Register(new() { Name = "B", Email = " ANNA@example.org ", Password = Password });
        Assert.That(result, Is.TypeOf<ConflictObjectResult>());
        Assert.That(Db.Users.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Login_IssuesNewSessionForExistingUser()
    {
        var first = await Register();
        var result = await auth.Login(new() { Email = first.Email, Password = Password });
        var session = (AuthResponseDto)((OkObjectResult)result).Value!;
        Assert.That(session.UserId, Is.EqualTo(first.UserId));
        Assert.That(session.AccessToken, Is.Not.Empty);
        Assert.That(session.RefreshToken, Is.Not.EqualTo(first.RefreshToken));
        Assert.That(Db.Users.AsNoTracking().Single().RefreshToken, Is.EqualTo(session.RefreshToken));
    }

    [Test]
    public async Task Login_WrongPasswordLeavesSessionIntact()
    {
        var first = await Register();
        var result = await auth.Login(new() { Email = first.Email, Password = "wrong" });
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
        Assert.That(Db.Users.AsNoTracking().Single().RefreshToken, Is.EqualTo(first.RefreshToken));
    }

    [Test]
    public async Task Refresh_RejectsReuseAfterRotation()
    {
        var first = await Register();
        var request = new RefreshTokenRequestDto { UserId = first.UserId, RefreshToken = first.RefreshToken };
        var result = (OkObjectResult)await auth.Refresh(request);
        var next = (AuthResponseDto)result.Value!;
        Assert.That(next.RefreshToken, Is.Not.EqualTo(first.RefreshToken));
        Db.ChangeTracker.Clear();
        Assert.That(await auth.Refresh(request), Is.TypeOf<UnauthorizedObjectResult>());
    }

    [Test]
    public async Task Refresh_RejectsExpiredToken()
    {
        var first = await Register();
        Db.Users.Single().RefreshTokenExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await Db.SaveChangesAsync();
        Assert.That(await auth.Refresh(new() { UserId = first.UserId, RefreshToken = first.RefreshToken }),
            Is.TypeOf<UnauthorizedObjectResult>());
    }

    [Test]
    public async Task Logout_ClearsTokenAndExpirationForCurrentUser()
    {
        var first = await Register();
        auth.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, first.UserId)]))
            }
        };
        Assert.That(await auth.Logout(), Is.TypeOf<OkResult>());
        var user = Db.Users.AsNoTracking().Single();
        Assert.That(user.RefreshToken, Is.Null);
        Assert.That(user.RefreshTokenExpiresAt, Is.Null);
    }
}
