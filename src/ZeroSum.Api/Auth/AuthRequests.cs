namespace ZeroSum.Api.Auth;

public record RegisterRequest(string UserName, string Email, string Password);

public record LoginRequest(string UserName, string Password);

public record ChangePasswordRequest(string OldPassword, string NewPassword);
