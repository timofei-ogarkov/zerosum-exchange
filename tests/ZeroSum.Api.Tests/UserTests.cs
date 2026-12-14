using Microsoft.AspNetCore.Identity;
using ZeroSum.Api.Auth;

namespace ZeroSum.Api.Tests;

public class UserTests
{
  [Fact]
  public void HashPassword_VerifiesOnlyTheSamePassword()
  {
    var hasher = new PasswordHasher<User>();
    var user = new User { Id = 1, UserName = "anna", Email = "anna@example.com" };

    var hash = hasher.HashPassword(user, "secret123");

    Assert.NotEqual("secret123", hash);
    Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, "secret123"));
    Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "secret124"));
  }
}
