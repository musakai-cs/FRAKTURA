using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fraktura.Models.Cards;

namespace Fraktura.Engine;

public sealed class CatalogParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public CardCatalogData ParseFromJson(string json)
    {
        var data = JsonSerializer.Deserialize<CardCatalogData>(json, JsonOptions);
        return Validate(data);
    }

    public CardCatalogData LoadFromFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Soubor katalogu karet nebyl nalezen: {filePath}");

        string json = File.ReadAllText(filePath);
        return ParseFromJson(json);
    }

    public async Task<CardCatalogData> LoadFromApiAsync(
        HttpClient httpClient,
        string apiEndpointUrl,
        CancellationToken cancellationToken = default)
    {
        var data = await httpClient.GetFromJsonAsync<CardCatalogData>(apiEndpointUrl, JsonOptions, cancellationToken);
        return Validate(data);
    }

    private static CardCatalogData Validate(CardCatalogData? data)
    {
        if (data is null || data.Cards.Count == 0)
            throw new InvalidOperationException("Katalog karet v JSONu je prázdný nebo neplatný.");

        return data;
    }
}