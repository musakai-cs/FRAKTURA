namespace Fraktura.Models.Match;

public sealed class MatchState
{
    public string MatchId { get; set; } = string.Empty;
    public int Round { get; set; } = 1;
    public int ActivePlayerIndex { get; set; } = 0;
    public int Energy { get; set; } = 3;
    public int MaxEnergy { get; set; } = 3;
    public PlayerState[] Players { get; set; } = [new PlayerState(), new PlayerState()];
    public List<string> Log { get; set; } = [];
    public bool IsFinished { get; set; }

    public MatchState Clone() => new()
    {
        MatchId = MatchId,
        Round = Round,
        ActivePlayerIndex = ActivePlayerIndex,
        Energy = Energy,
        MaxEnergy = MaxEnergy,
        Players = [Players[0].Clone(), Players[1].Clone()],
        Log = [.. Log],
        IsFinished = IsFinished
    };
}