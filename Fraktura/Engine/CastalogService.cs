using Fraktura.Models.Cards;

namespace Fraktura.Engine;

public sealed class CatalogService
{
    private Dictionary<string, Card> _cardsById = new(StringComparer.OrdinalIgnoreCase);
    private List<Card> _allCards = [];
    private List<string> _starterDeckTemplate = [];

    public IReadOnlyList<Card> Cards => _allCards;

    public CatalogService(CatalogParser parser, IWebHostEnvironment env)
    {
        string webRoot = string.IsNullOrWhiteSpace(env.WebRootPath)
            ? Path.Combine(env.ContentRootPath, "wwwroot")
            : env.WebRootPath;

        string jsonPath = Path.Combine(webRoot, "data", "cards.json");
        var catalogData = parser.LoadFromFile(jsonPath);
        ApplyCatalogData(catalogData);
    }

    public void ApplyCatalogData(CardCatalogData data)
    {
        _allCards = data.Cards;
        _cardsById = data.Cards.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        _starterDeckTemplate = data.StarterDeck;
    }

    public Card Get(string cardId) =>
        _cardsById.TryGetValue(cardId, out var card)
            ? card
            : throw new KeyNotFoundException($"Karta s ID '{cardId}' nebyla v katalogu nalezena.");

    public Card? TryGet(string? cardId) =>
        cardId is not null && _cardsById.TryGetValue(cardId, out var card) ? card : null;

    public List<CardInstance> CreateShuffledDeck(string matchId, int ownerIndex)
    {
        var ids = _starterDeckTemplate.ToArray();

        for (int i = ids.Length - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }

        return ids.Select((cardId, i) => new CardInstance
        {
            CardId = cardId,
            InstanceId = $"{matchId}_p{ownerIndex + 1}_{(i + 1):D3}"
        }).ToList();
    }
}