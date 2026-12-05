namespace WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;

/// <summary>Refers to what kind of subject a post is about.</summary>
public enum PostSubjectType
{
    /// <summary>Refers to an event.</summary>
    Event,

    /// <summary>Refers to a listing.</summary>
    Listing,

    /// <summary>Refers to a post about neither.</summary>
    None,

    /// <summary>Refers to a post the model could not place.</summary>
    Unsure,
}
