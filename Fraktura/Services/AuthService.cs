using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Fraktura.Models.Auth;

namespace Fraktura.Services;

public sealed class AuthService
{
    private readonly ConcurrentDictionary<string, UserAccount> _accounts = new(StringComparer.OrdinalIgnoreCase);

    public AuthResult Register(string username, string password)
    {
        username = username.Trim();
        if (username.Length is < 1 or > 24)
            return AuthResult.Failure("Zadej jméno o délce 1 až 24 znaků.");

        if (password.Length < 4)
            return AuthResult.Failure("Heslo musí mít alespoň 4 znaky.");

        var account = new UserAccount
        {
            Token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24)),
            Username = username,
            PasswordHash = HashPassword(password)
        };

        if (!_accounts.TryAdd(username, account))
            return AuthResult.Failure("Toto jméno je již registrované. Zvol jiné nebo se přihlas.");

        return AuthResult.Success(account);
    }

    public AuthResult Login(string username, string password)
    {
        username = username.Trim();
        if (!_accounts.TryGetValue(username, out var account))
            return AuthResult.Failure("Uživatel nebyl nalezen.");

        if (account.PasswordHash != HashPassword(password))
            return AuthResult.Failure("Nesprávné heslo.");

        return AuthResult.Success(account);
    }

    private static string HashPassword(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
}