namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Integrations.Captcha;

/// <summary>Identifies the explicitly supported token-task formats.</summary>
public enum CaptchaType
{
    /// <summary>A reCAPTCHA v2 token task.</summary>
    RecaptchaV2,
    /// <summary>A Cloudflare Turnstile token task.</summary>
    Turnstile,
}
