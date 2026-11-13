using Fraktura.Enums;

namespace Fraktura.Models.Board;

public sealed class TurnActionRecord
{
    public required string InstanceId { get; init; }
    public required string CardId { get; init; }
    public EraType Era { get; set; }
    public string? AnchoredUnitId { get; set; }
    public string? SacrificeUnitId { get; set; }
    public string? TargetUnitId { get; set; }

    public TurnActionRecord Clone() => new()
    {
        InstanceId = InstanceId,
        CardId = CardId,
        Era = Era,
        AnchoredUnitId = AnchoredUnitId,
        SacrificeUnitId = SacrificeUnitId,
        TargetUnitId = TargetUnitId
    };
}