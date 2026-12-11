using WoD.Sdk.Beta.Be.Parties.Models;


namespace WoD.Sdk.Beta.Be.Parties.Organizations.Models;

/// <summary>Represents an organization: a legal entity, which can own other organizations.</summary>
public interface IOrganization : IParty
{
    /// <summary>Gets the organization's registered name, as on its documents.</summary>
    string LegalName { get; }

    /// <summary>Gets the organization's legal form, as its country names it.</summary>
    string LegalForm { get; }
}
