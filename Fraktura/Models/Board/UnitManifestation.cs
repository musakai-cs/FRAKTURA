using Fraktura.Enums;

namespace Fraktura.Models.Board;

public sealed class UnitManifestation
{
    public string Id { get; set; } = string.Empty;
    public string InstanceId { get; set; } = string.Empty;
    public string CardId { get; set; } = string.Empty;
    public EraType Era { get; set; }
    public int Power { get; set; }
    public int Hp { get; set; }
    public bool IsAnchored { get; set; }
    public string? ParentId { get; set; }
    public bool IsReady { get; set; }
    public bool HasAttacked { get; set; }
    public int BornRound { get; set; }
    public bool IsPhantom { get; set; }

    public int PendingDamage { get; set; }
    public bool IsAttacking { get; set; }
    public bool HitStability { get; set; }
    public DestructionType Destruction { get; set; } = DestructionType.None;
    public bool IsExiting { get; set; }

    public string ShortId => Id.Length > 8 ? Id[^8..] : Id;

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
        IsPhantom = IsPhantom,
        PendingDamage = PendingDamage,
        IsAttacking = IsAttacking,
        HitStability = HitStability,
        Destruction = Destruction,
        IsExiting = IsExiting
    };
}