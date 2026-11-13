namespace Fraktura.Models.Auth;

public sealed record AuthResult(
    bool Succeeded,
    string ErrorMessage,
    UserAccount? Account = null
)
{
    public static AuthResult Success(UserAccount account) => new(true, string.Empty, account);
    public static AuthResult Failure(string error) => new(false, error, null);
}