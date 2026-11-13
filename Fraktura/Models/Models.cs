namespace Fraktura.Models;

public static class EraNames
{
    public static readonly string[] All = ["Minulost", "Přítomnost", "Budoucnost"];
    public static string Get(int era) => era is >= 0 and < 3 ? All[era] : "Neznámé";
}

public sealed record CardDef(
    string Id,
    string Name,
    int Cost,
    int Power,
    int Hp,
    int[] Eras,
    string Desc,
    bool IsSpell = false,
    bool IsPhantom = false,
    bool IsParadox = false
)
{
    public bool IsQuickCard => Id is "heal" or "phantom";
    public string ArtPath => $"art/{Id}.webp";
}

public sealed class CardInHand
{
    public required string Type { get; init; }
    public required string InstanceId { get; init; }

    public CardInHand Clone() => new()
    {
        Type = Type,
        InstanceId = InstanceId
    };
}

public sealed class BoardUnit
{
    public required string Id { get; set; }
    public required string InstanceId { get; init; }
    public required string Card { get; init; }
    public int Era { get; set; }
    public int Power { get; set; }
    public int Hp { get; set; }
    public bool Anchor { get; set; }
    public string? Parent { get; set; }
    public bool Ready { get; set; }
    public bool Attacked { get; set; }
    public int Born { get; set; }
    public bool Phantom { get; set; }

    public string ShortId => Id.Contains('_')
        ? string.Join("_", Id.Split('_').TakeLast(2))
        : Id;

    public BoardUnit Clone() => new()
    {
        Id = Id,
        InstanceId = InstanceId,
        Card = Card,
        Era = Era,
        Power = Power,
        Hp = Hp,
        Anchor = Anchor,
        Parent = Parent,
        Ready = Ready,
        Attacked = Attacked,
        Born = Born,
        Phantom = Phantom
    };
}

public sealed class TurnPlayRecord
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public int Era { get; set; }
    public string? Anchor { get; set; }
    public string? Sacrifice { get; set; }
    public string? Target { get; set; }

    public TurnPlayRecord Clone() => new()
    {
        Id = Id,
        Type = Type,
        Era = Era,
        Anchor = Anchor,
        Sacrifice = Sacrifice,
        Target = Target
    };
}

public sealed class PlayerData
{
    public int Hp { get; set; } = 20;
    public int Bonus { get; set; } = 0;
    public List<CardInHand> Deck { get; set; } = [];
    public List<CardInHand> Hand { get; set; } = [];
    public List<BoardUnit> Units { get; set; } = [];
    public int[] Scars { get; set; } = [0, 0, 0];

    public PlayerData Clone() => new()
    {
        Hp = Hp,
        Bonus = Bonus,
        Deck = Deck.Select(d => d.Clone()).ToList(),
        Hand = Hand.Select(h => h.Clone()).ToList(),
        Units = Units.Select(u => u.Clone()).ToList(),
        Scars = [.. Scars]
    };
}

public sealed record LostUnitEntry(
    string Name,
    string Card,
    int Era,
    string Reason
);

public sealed class PendingBattleReport
{
    public required List<LostUnitEntry>[] Losses { get; init; }
    public required List<string> Events { get; init; }
    public required int[] HpBefore { get; init; }
    public required int[] HpAfter { get; init; }
}

public sealed class MatchState
{
    public string MatchId { get; set; } = string.Empty;
    public int Round { get; set; } = 1;
    public int Turn { get; set; } = 0;
    public int Energy { get; set; } = 3;
    public int MaxEnergy { get; set; } = 3;
    public PlayerData[] Players { get; set; } = [new PlayerData(), new PlayerData()];
    public List<string> Log { get; set; } = [];
    public bool Finished { get; set; }

    public MatchState Clone() => new()
    {
        MatchId = MatchId,
        Round = Round,
        Turn = Turn,
        Energy = Energy,
        MaxEnergy = MaxEnergy,
        Players = [Players[0].Clone(), Players[1].Clone()],
        Log = [.. Log],
        Finished = Finished
    };
}

public sealed class UserAccount
{
    public required string Token { get; init; }
    public required string Username { get; set; }
    public required string PasswordHash { get; init; }
}