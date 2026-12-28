namespace WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

/// <summary>Refers to the kind of check or refusal a host put between a request and its content.</summary>
public enum ChallengeType
{
    /// <summary>A JavaScript interstitial.</summary>
    JsInterstitial,

    /// <summary>A reCAPTCHA widget.</summary>
    CaptchaRecaptcha,

    /// <summary>An hCaptcha widget.</summary>
    CaptchaHcaptcha,

    /// <summary>A Cloudflare Turnstile widget.</summary>
    CaptchaTurnstile,

    /// <summary>A GeeTest widget.</summary>
    CaptchaGeetest,

    /// <summary>A friction challenge, such as OLX's, that is not blank.</summary>
    CaptchaFriction,

    /// <summary>A captcha of another kind.</summary>
    CaptchaOther,

    /// <summary>A waiting room or queue page.</summary>
    WaitingRoom,

    /// <summary>A wall that asks to sign in.</summary>
    LoginWall,

    /// <summary>A refusal of the country or region the request comes from.</summary>
    GeoBlock,

    /// <summary>A refusal for legal reasons (451) that names no region.</summary>
    LegalRestriction,
}
