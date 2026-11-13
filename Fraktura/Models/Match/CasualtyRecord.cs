using Fraktura.Enums;

namespace Fraktura.Models.Match;

public sealed record CasualtyRecord(
    string Name,
    string CardId,
    EraType Era,
    string Reason
);