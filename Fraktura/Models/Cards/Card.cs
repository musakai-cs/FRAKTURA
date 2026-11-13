using System.Text.Json.Serialization;
using Fraktura.Enums;

namespace Fraktura.Models.Cards;

public sealed record Card(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("cost")] int Cost,
    [property: JsonPropertyName("power")] int Power,
    [property: JsonPropertyName("hp")] int Hp,
    [property: JsonPropertyName("eras")] EraType[] Eras,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("isSpell")] bool IsSpell = false,
    [property: JsonPropertyName("isPhantom")] bool IsPhantom = false,
    [property: JsonPropertyName("isParadox")] bool IsParadox = false
)
{
    [JsonIgnore]
    public bool IsQuickCard => Id is "heal" or "phantom";

    [JsonIgnore]
    public string ArtPath => $"art/{Id}.webp";
}