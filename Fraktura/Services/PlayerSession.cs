using System.Security.Cryptography;
using Fraktura.Models.Auth;

namespace Fraktura.Services;

public sealed class PlayerSession
{
    public string Token { get; private set; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
    public string PlayerName { get; set; } = string.Empty;
    public bool IsRegistered { get; private set; }
    public UserAccount? Account { get; private set; }

    public void RestoreFromStorage(string? savedToken, string? savedName)
    {
        if (!IsRegistered && !string.IsNullOrWhiteSpace(savedToken) && savedToken.Length == 48)
        {
            Token = savedToken;
        }

        if (string.IsNullOrWhiteSpace(PlayerName) && !string.IsNullOrWhiteSpace(savedName))
        {
            PlayerName = savedName.Trim();
        }
    }

    public void SignIn(UserAccount account)
    {
        Token = account.Token;
        PlayerName = account.Username;
        IsRegistered = true;
        Account = account;
    }

    public void SignOutToGuest()
    {
        Token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
        IsRegistered = false;
        Account = null;
    }
}