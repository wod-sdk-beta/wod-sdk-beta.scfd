namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents a request's turn with the host's lock held, or the refusal that ends the fetch.</summary>
internal sealed record HostTurn(
    HttpResponseMessage? Refusal,
    IFetchHostLease? Lease,
    DateTimeOffset Start,
    TimeSpan Gap,
    ResponseValidators? Validators,
    bool IsSharedCache)
{
    internal HostTurn(HttpResponseMessage refusal) : this(refusal, null, default, default, null, false)
    {
    }
}
