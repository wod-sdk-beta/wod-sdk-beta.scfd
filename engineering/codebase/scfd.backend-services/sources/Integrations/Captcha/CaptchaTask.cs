namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Integrations.Captcha;

/// <summary>Represents a token-task request.</summary>
public sealed record CaptchaTask
{
    /// <summary>Gets the supported task kind.</summary>
    public required CaptchaType Type { get; init; }
    /// <summary>Gets the source page URL.</summary>
    public required Uri WebsiteUrl { get; init; }
    /// <summary>Gets the widget's public site key.</summary>
    public required string SiteKey { get; init; }
    /// <summary>Gets whether the reCAPTCHA v2 widget is invisible.</summary>
    public bool IsInvisible { get; init; }
    /// <summary>Gets a Turnstile action explicitly captured by the source adapter.</summary>
    public string? Action { get; init; }
    /// <summary>Gets Turnstile challenge data explicitly supplied by the source adapter.</summary>
    public string? Data { get; init; }
    /// <summary>Gets Turnstile page data explicitly supplied by the source adapter.</summary>
    public string? PageData { get; init; }

    /// <summary>Returns the task kind without page URLs or opaque challenge data.</summary>
    public override string ToString()
    {
        return $"CAPTCHA {Type}";
    }
}
