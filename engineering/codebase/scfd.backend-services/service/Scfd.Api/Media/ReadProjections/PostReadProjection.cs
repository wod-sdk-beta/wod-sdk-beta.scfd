namespace Scfd.Api.Media.ReadProjections;

/// <summary>Represents one grouped read of a source's linked posts: how many carry a contact, phone or email.</summary>
internal sealed record PostReadProjection(
    long Total,
    long WithContact,
    long WithPhone,
    long WithEmail);
