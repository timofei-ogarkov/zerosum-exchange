namespace ZeroSum.Api.Auth;

public class User
{
    public long Id { get; set; }
    public required string UserName { get; set; }
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public bool IsDeleted { get; set; }
}
