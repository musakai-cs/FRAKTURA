using System.Text.Json.Serialization;

namespace Fraktura.Models.Cards;

public sealed class CardCatalogData
{
    [JsonPropertyName("starterDeck")]
    public List<string> StarterDeck { get; init; } = [];

    [JsonPropertyName("cards")]
    public List<Card> Cards { get; init; } = [];
}