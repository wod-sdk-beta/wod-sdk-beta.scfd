using System.Collections.Frozen;
using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Facebook.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Threads.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.TikTok.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.X.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.YouTube.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;

/// <summary>Validates a post source's declaration specification.</summary>
/// <remarks>The address is validated strictly and never rewritten, so the registry stores the declared one: every type takes an
/// absolute http or https address with no fragment that equals its own <see cref="Uri.AbsoluteUri"/> (a lowercase scheme and host,
/// a root path, no default port and no unescaped character) within <see cref="PostSourceConstants.MaxUrlLength"/> characters; a
/// website takes any such address and every other type exactly its platform's address, whose host, shape and handle pattern the
/// social media package holds: <c>https://t.me/{channel}</c> for Telegram, <c>https://www.instagram.com/{account}/</c> for
/// Instagram, <c>https://x.com/{handle}</c> for X, <c>https://www.facebook.com/{username}</c> for Facebook,
/// <c>https://www.whatsapp.com/channel/{id}</c> for WhatsApp, <c>https://www.youtube.com/@{handle}</c> for YouTube,
/// <c>https://www.threads.com/@{handle}</c> for Threads and <c>https://www.tiktok.com/@{handle}</c> for TikTok. Every refusal of
/// the address is a failure on <see cref="PostSourceSpec.Url"/>. The read method is one the type allows
/// (<see cref="PostSourceTypeConstants.ReadMethods"/>); any other pair is a failure on <see cref="PostSourceSpec.ReadMethod"/>.</remarks>
public sealed partial class PostSourceSpecValidator : AbstractValidator<PostSourceSpec>
{
    /// <summary>Holds the exact address shape of each platform's type; a website has none.</summary>
    private static readonly FrozenDictionary<PostSourceType, AddressShape> Shapes = new Dictionary<PostSourceType, AddressShape>
    {
        [PostSourceType.Telegram] = new(TelegramConstants.UrlPrefix, string.Empty, "channel", TelegramConstants.ChannelPattern, TelegramChannel()),
        [PostSourceType.Instagram] = new(InstagramConstants.UrlPrefix, InstagramConstants.UrlSuffix, "account", InstagramConstants.AccountPattern, InstagramAccount()),
        [PostSourceType.X] = new(XConstants.UrlPrefix, string.Empty, "handle", XConstants.HandlePattern, XHandle()),
        [PostSourceType.Facebook] = new(FacebookConstants.UrlPrefix, string.Empty, "username", FacebookConstants.UsernamePattern, FacebookUsername()),
        [PostSourceType.WhatsApp] = new(WhatsAppConstants.UrlPrefix, string.Empty, "id", WhatsAppConstants.ChannelIdPattern, WhatsAppChannelId()),
        [PostSourceType.YouTube] = new(YouTubeConstants.UrlPrefix, string.Empty, "handle", YouTubeConstants.HandlePattern, YouTubeHandle()),
        [PostSourceType.Threads] = new(ThreadsConstants.UrlPrefix, string.Empty, "handle", ThreadsConstants.HandlePattern, ThreadsHandle()),
        [PostSourceType.TikTok] = new(TikTokConstants.UrlPrefix, string.Empty, "handle", TikTokConstants.HandlePattern, TikTokHandle()),
    }.ToFrozenDictionary();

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
            .Must((spec, url) => HasExactAddress(spec.Type, url))
            .WithMessage(spec => $"Supply a {spec.Type} source as {Shapes[spec.Type].Describe()}, with no query, fragment or other segment.");

        RuleFor(spec => spec.ReadMethod)
            .IsInEnum()
            .Must((spec, readMethod) => !Enum.IsDefined(spec.Type) || PostSourceTypeConstants.AllowsReadMethod(spec.Type, readMethod))
            .WithMessage(spec => $"Supply a read method a {spec.Type} source allows: {string.Join(", ", PostSourceTypeConstants.ReadMethods[spec.Type].Order())}.");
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

    /// <summary>Checks that a platform's address is exactly its shape: its prefix, a handle that matches the pattern, then its suffix.</summary>
    private static bool HasExactAddress(PostSourceType type, Uri url)
    {
        if (!Shapes.TryGetValue(type, out var shape))
            return true;

        var address = url.AbsoluteUri;

        return address.Length > shape.Prefix.Length + shape.Suffix.Length
            && address.StartsWith(shape.Prefix, StringComparison.Ordinal)
            && address.EndsWith(shape.Suffix, StringComparison.Ordinal)
            && shape.Pattern.IsMatch(address[shape.Prefix.Length..^shape.Suffix.Length]);
    }

    /// <summary>Matches a Telegram channel's public username.</summary>
    [GeneratedRegex(TelegramConstants.ChannelPattern, RegexOptions.CultureInvariant)]
    private static partial Regex TelegramChannel();

    /// <summary>Matches an Instagram account's name.</summary>
    [GeneratedRegex(InstagramConstants.AccountPattern, RegexOptions.CultureInvariant)]
    private static partial Regex InstagramAccount();

    /// <summary>Matches an X account's handle.</summary>
    [GeneratedRegex(XConstants.HandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex XHandle();

    /// <summary>Matches a Facebook page's or profile's username.</summary>
    [GeneratedRegex(FacebookConstants.UsernamePattern, RegexOptions.CultureInvariant)]
    private static partial Regex FacebookUsername();

    /// <summary>Matches a WhatsApp channel's id.</summary>
    [GeneratedRegex(WhatsAppConstants.ChannelIdPattern, RegexOptions.CultureInvariant)]
    private static partial Regex WhatsAppChannelId();

    /// <summary>Matches a YouTube channel's handle.</summary>
    [GeneratedRegex(YouTubeConstants.HandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex YouTubeHandle();

    /// <summary>Matches a Threads account's handle.</summary>
    [GeneratedRegex(ThreadsConstants.HandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex ThreadsHandle();

    /// <summary>Matches a TikTok account's handle.</summary>
    [GeneratedRegex(TikTokConstants.HandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex TikTokHandle();

    /// <summary>Holds what surrounds a platform address's handle and the pattern the handle matches.</summary>
    /// <param name="Prefix">What precedes the handle, the scheme and host included.</param>
    /// <param name="Suffix">What follows the handle.</param>
    /// <param name="Handle">What the handle is called in a refusal message.</param>
    /// <param name="PatternText">The handle pattern as the social media package states it.</param>
    /// <param name="Pattern">The compiled handle pattern.</param>
    private sealed record AddressShape(string Prefix, string Suffix, string Handle, string PatternText, Regex Pattern)
    {
        public string Describe() => $"{Prefix}{{{Handle}}}{Suffix} where the {Handle} matches {PatternText}";
    }
}
