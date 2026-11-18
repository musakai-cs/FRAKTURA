namespace Fraktura.Models.Cards;

public sealed class CardInstance
{
    public required string CardId { get; init; }
    public required string InstanceId { get; init; }

    public CardInstance Clone() => new()
    {
        CardId = CardId,
        InstanceId = InstanceId
    };
}