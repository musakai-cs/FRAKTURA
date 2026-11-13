namespace Fraktura.Models.Auth;

public sealed class UserAccount
{
    public required string Token { get; init; }
    public required string Username { get; set; }
    public required string PasswordHash { get; init; }
}