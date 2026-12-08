using Fraktura.Engine;

namespace Fraktura.Models.Lobby;

public sealed class GameRoom
{
    public string Id { get; set; } = string.Empty;
    public List<RoomPlayer> Players { get; set; } = [];
    public int Version { get; set; }
    public DateTime Touched { get; set; } = DateTime.UtcNow;
    public GameEngine? Game { get; set; }

    public DateTime? PauseDeadlineUtc { get; set; }
    public int PauseVersion { get; set; }

    public bool IsPaused => PauseDeadlineUtc is not null && Game is { State.IsFinished: false };
}