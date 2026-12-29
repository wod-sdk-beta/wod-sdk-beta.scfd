using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Extensions;

/// <summary>Extends the content publishers domain with a specification derived from an organization's brand.</summary>
public static class ContentPublisherExtensions
{
    /// <summary>Builds the specification of the publisher an organization runs under its brand.</summary>
    /// <param name="brand">The brand the publisher shows.</param>
    /// <param name="organization">The organization that carries the brand.</param>
    /// <returns>The specification: the organization's key and the brand's name, default description and logo.</returns>
    /// <exception cref="ArgumentException">Thrown when the brand belongs to another organization.</exception>
    public static ContentPublisherSpec ToContentPublisherSpec(this IBrand brand, IOrganization organization)
    {
        ArgumentNullException.ThrowIfNull(brand);
        ArgumentNullException.ThrowIfNull(organization);

        if (brand.OrganizationKey != organization.Key)
            throw new ArgumentException($"Brand {brand.Key} belongs to {brand.OrganizationKey}, not to {organization.Key}.", nameof(brand));

        return new ContentPublisherSpec
        {
            Key = organization.Key,
            Name = brand.Name,
            Description = brand.Description.Text,
            Logo = brand.Logo,
        };
    }
}
