namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Refers to the operator's switch on collecting a source; the stricter of source and host wins.</summary>
public enum PostSourcePermission
{
    /// <summary>Post FollowUp Capture freely; the default.</summary>
    Open,

    /// <summary>Not scheduled until granted; manual entry only.</summary>
    Restricted,

    /// <summary>Permission was granted after a restriction.</summary>
    Granted,

    /// <summary>A takedown: nothing is scheduled.</summary>
    Denied,
}
