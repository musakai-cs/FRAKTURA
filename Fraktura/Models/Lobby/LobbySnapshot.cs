using Fraktura.Engine;
using Fraktura.Enums;

namespace Fraktura.Models.Lobby;

public sealed class LobbySnapshot
{
    public LobbyStatus Status { get; init; } = LobbyStatus.Lobby;
    public string? RoomId { get; init; }
    public int Seat { get; init; } = -1;
    public string[] Names { get; init; } = [];
    public int Version { get; init; }
    public GameEngine? Engine { get; init; }

    public bool IsPaused { get; init; }
    public DateTime? PauseDeadlineUtc { get; init; }
    public string? DisconnectedPlayerName { get; init; }
    public bool CanRejoinMatch { get; init; }
    public string? RejoinOpponentName { get; init; }
}