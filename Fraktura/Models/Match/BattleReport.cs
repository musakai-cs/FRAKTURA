namespace Fraktura.Models.Match;

public sealed class BattleReport
{
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public List<CasualtyRecord>[] Casualties { get; init; } = [[], []];
    public List<string> Events { get; init; } = [];
    public int[] StabilityBefore { get; init; } = new int[2];
    public int[] StabilityAfter { get; init; } = new int[2];
    public int[] DirectDamageTaken { get; init; } = new int[2];
    public HashSet<int> ReadyPlayers { get; } = [];
}