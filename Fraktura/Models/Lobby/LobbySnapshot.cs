using Fraktura.Engine;
using Fraktura.Enums;

namespace Fraktura.Models.Lobby;

public sealed class LobbySnapshot
{
    public required LobbyStatus Status { get; init; }
    public string? RoomId { get; init; }
    public int Seat { get; init; }
    public string[] Names { get; init; } = [];
    public int Version { get; init; }
    public GameEngine? Engine { get; init; }
}