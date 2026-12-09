using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;

/// <summary>Validates a post source's declaration specification.</summary>
/// <remarks>The address is validated strictly and never rewritten, so the registry stores the declared one: every type takes an
/// absolute http or https address with no fragment that equals its own <see cref="Uri.AbsoluteUri"/> (a lowercase scheme and host,
/// a root path, no default port and no unescaped character) within <see cref="PostSourceConstants.MaxUrlLength"/> characters; a
/// Telegram source is exactly <c>https://t.me/{channel}</c> and an Instagram source exactly
/// <c>https://www.instagram.com/{account}/</c>. Every refusal is a failure on <see cref="PostSourceSpec.Url"/>.</remarks>
public sealed partial class PostSourceSpecValidator : AbstractValidator<PostSourceSpec>
{
    private static readonly string TelegramPrefix = $"https://{TelegramConstants.Host}/";
    private static readonly string InstagramPrefix = $"https://{InstagramConstants.Host}/";

    /// <summary>Initializes the rules for source specifications.</summary>
    public PostSourceSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeAPostSourceKey();

        RuleFor(spec => spec.PostPublisherKey)
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxKeyLength)
            .Matches(PostPublisherConstants.KeyPattern)
            .WithMessage("Supply the publisher key in lowercase snake_case.");

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(PostSourceConstants.MaxNameLength)
            .MustBeTrimmed("Supply the source name without leading or trailing whitespace.");

        RuleFor(spec => spec.Type)
            .IsInEnum();

        RuleFor(spec => spec.Url)
            .NotNull()
            .WithMessage("Supply the source URL.")
            .Must(IsHttpUrl)
            .WithMessage("Supply the source URL as an absolute http or https address.")
            .Must(HasNoFragment)
            .WithMessage("Supply the source URL without a fragment.")
            .Must(IsAbsoluteForm)
            .WithMessage("Supply the source URL exactly as its absolute form: a lowercase scheme and host, a root path, no default port and no unescaped character.")
            .Must(IsWithinMaxUrlLength)
            .WithMessage($"Supply the source URL within {PostSourceConstants.MaxUrlLength} characters.")
            .Must((spec, url) => spec.Type != PostSourceType.Telegram || IsTelegramChannel(url))
            .WithMessage($"Supply a Telegram source as {TelegramPrefix} and the channel's lowercase public username of 4-32 letters, digits and underscores, with no /s/ preview segment, query or trailing slash.")
            .Must((spec, url) => spec.Type != PostSourceType.Instagram || IsInstagramAccount(url))
            .WithMessage($"Supply an Instagram source as {InstagramPrefix} and the account's lowercase name followed by a slash, with no query.");

        RuleFor(spec => spec.ReadMethod)
            .IsInEnum();
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<PostSourceSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a source specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }

    private static bool IsHttpUrl(Uri url) =>
        url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);

    private static bool HasNoFragment(Uri url) => !url.AbsoluteUri.Contains('#');

    private static bool IsAbsoluteForm(Uri url) => string.Equals(url.OriginalString, url.AbsoluteUri, StringComparison.Ordinal);

    /// <summary>Measures the one string the address is: the declared form, which equals the stored form once it is absolute.</summary>
    private static bool IsWithinMaxUrlLength(Uri url) => url.AbsoluteUri.Length <= PostSourceConstants.MaxUrlLength;

    private static bool IsTelegramChannel(Uri url) =>
        url.AbsoluteUri.StartsWith(TelegramPrefix, StringComparison.Ordinal)
        && TelegramChannel().IsMatch(url.AbsoluteUri[TelegramPrefix.Length..]);

    private static bool IsInstagramAccount(Uri url)
    {
        var address = url.AbsoluteUri;

        if (!address.StartsWith(InstagramPrefix, StringComparison.Ordinal))
            return false;

        var rest = address[InstagramPrefix.Length..];

        if (rest.Length < 2 || rest[^1] != '/')
            return false;

        var account = rest[..^1];

        return account.AsSpan().IndexOfAny('/', '?', '#') < 0 && string.Equals(account, account.ToLowerInvariant(), StringComparison.Ordinal);
    }

    /// <summary>Matches a Telegram channel's public username: a lowercase letter, then 3 to 31 lowercase letters, digits or underscores.</summary>
    [GeneratedRegex("^[a-z][a-z0-9_]{3,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex TelegramChannel();
}
