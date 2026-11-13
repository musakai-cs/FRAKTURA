namespace Fraktura.Models.Match;

public sealed class BattleReport
{
    public required List<CasualtyRecord>[] Casualties { get; init; }
    public required List<string> Events { get; init; }
    public required int[] StabilityBefore { get; init; }
    public required int[] StabilityAfter { get; init; }
}