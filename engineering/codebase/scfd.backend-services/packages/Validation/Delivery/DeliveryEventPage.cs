namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents the page of events a pull asks for; its cursor is judged beside the subscription.</summary>
/// <param name="Limit">The most events to return.</param>
internal sealed record DeliveryEventPage(int Limit);
