using Fraktura.Engine;

namespace Fraktura.Models.Lobby;

public sealed class GameRoom
{
    public required string Id { get; init; }
    public List<RoomPlayer> Players { get; init; } = [];
    public int Version { get; set; }
    public DateTime Touched { get; set; } = DateTime.UtcNow;
    public GameEngine? Game { get; set; }
}