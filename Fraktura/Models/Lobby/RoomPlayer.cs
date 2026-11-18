namespace Fraktura.Models.Lobby;

public sealed class RoomPlayer
{
    public required string Token { get; init; }
    public required string Name { get; set; }
    public DateTime Touched { get; set; } = DateTime.UtcNow;
}