namespace Fraktura.Models.Lobby;

public sealed class RoomPlayer
{
    public string Token { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime Touched { get; set; } = DateTime.UtcNow;
    public DateTime? DisconnectedAtUtc { get; set; }
    public bool LeftToLobby { get; set; }

    public bool IsUnavailable => DisconnectedAtUtc is not null || LeftToLobby;
}