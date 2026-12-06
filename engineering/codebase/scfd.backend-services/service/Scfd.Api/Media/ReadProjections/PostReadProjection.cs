namespace Scfd.Api.Media.ReadProjections;

/// <summary>Represents one grouped read of a source's linked posts: how many there are and how many carry a contact, a phone or an email.</summary>
internal sealed record PostReadProjection(long Total, long WithContact, long WithPhone, long WithEmail);
