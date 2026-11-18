using Fraktura.Enums;

namespace Fraktura.Models.Board;

public sealed class UnitManifestation
{
    public required string Id { get; set; }
    public required string InstanceId { get; init; }
    public required string CardId { get; init; }
    public EraType Era { get; set; }
    public int Power { get; set; }
    public int Hp { get; set; }
    public bool IsAnchored { get; set; }
    public string? ParentId { get; set; }
    public bool IsReady { get; set; }
    public bool HasAttacked { get; set; }
    public int BornRound { get; set; }
    public bool IsPhantom { get; set; }

    public string ShortId => Id.Contains('_')
        ? string.Join("_", Id.Split('_').TakeLast(2))
        : Id;

    public UnitManifestation Clone() => new()
    {
        Id = Id,
        InstanceId = InstanceId,
        CardId = CardId,
        Era = Era,
        Power = Power,
        Hp = Hp,
        IsAnchored = IsAnchored,
        ParentId = ParentId,
        IsReady = IsReady,
        HasAttacked = HasAttacked,
        BornRound = BornRound,
        IsPhantom = IsPhantom
    };
}