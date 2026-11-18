using Fraktura.Enums;

namespace Fraktura.Extensions;

public static class EraTypeExtensions
{
    public static readonly IReadOnlyList<EraType> All =
    [
        EraType.Past,
        EraType.Present,
        EraType.Future
    ];

    public static string ToDisplayName(this EraType era) => era switch
    {
        EraType.Past => "Minulost",
        EraType.Present => "Přítomnost",
        EraType.Future => "Budoucnost",
        _ => "Neznámé"
    };
}