namespace WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

/// <summary>Refers to the dates used to filter and sort posts.</summary>
public enum PostSearchDateType
{
    /// <summary>The post publication day in UTC.</summary>
    PostDate,

    /// <summary>The first Post FollowUp Capture day in UTC.</summary>
    CollectedDate,

    /// <summary>The event's stated calendar days.</summary>
    EventDate,
}
