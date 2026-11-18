using Fraktura.Enums;
using Fraktura.Models.Board;
using Fraktura.Models.Cards;

namespace Fraktura.Models.Match;

public sealed class PlayerState
{
    public int Stability { get; set; } = 20;
    public int BonusEnergy { get; set; } = 0;
    public List<CardInstance> Deck { get; set; } = [];
    public List<CardInstance> Hand { get; set; } = [];
    public List<UnitManifestation> Units { get; set; } = [];
    public int[] Scars { get; set; } = [0, 0, 0];

    public bool HasActiveScar(EraType era, int currentRound) =>
        Scars[(int)era] > currentRound;

    public void ApplyScar(EraType era, int untilRound) =>
        Scars[(int)era] = Math.Max(Scars[(int)era], untilRound);

    public PlayerState Clone() => new()
    {
        Stability = Stability,
        BonusEnergy = BonusEnergy,
        Deck = Deck.Select(d => d.Clone()).ToList(),
        Hand = Hand.Select(h => h.Clone()).ToList(),
        Units = Units.Select(u => u.Clone()).ToList(),
        Scars = [.. Scars]
    };
}