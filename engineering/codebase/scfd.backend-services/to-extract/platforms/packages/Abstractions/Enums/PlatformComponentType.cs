namespace WoD.Sdk.Beta.Be.Platforms.Enums;

/// <summary>Refers to a surface a platform offers.</summary>
public enum PlatformComponentType
{
    /// <summary>Refers to an account's public page.</summary>
    Profile,

    /// <summary>Refers to following or subscribing to an account.</summary>
    Follow,

    /// <summary>Refers to a stream of posts from followed or recommended accounts.</summary>
    Feed,

    /// <summary>Refers to replies under a post.</summary>
    Comment,

    /// <summary>Refers to a post whose main content is text.</summary>
    TextPost,

    /// <summary>Refers to a post whose main content is one photo.</summary>
    PhotoPost,

    /// <summary>Refers to a post of several ordered photos or videos, swiped through.</summary>
    CarouselPost,

    /// <summary>Refers to a vertical video shown in a swipe feed.</summary>
    ShortVideoPost,

    /// <summary>Refers to a landscape video shown on its own watch page.</summary>
    LongVideoPost,

    /// <summary>Refers to a post that expires after a set time.</summary>
    StoryPost,

    /// <summary>Refers to video broadcast in real time.</summary>
    LiveStream,

    /// <summary>Refers to a long-form page of text and media.</summary>
    Article,

    /// <summary>Refers to messages between two accounts.</summary>
    PrivateChat,

    /// <summary>Refers to messages among several members.</summary>
    GroupChat,

    /// <summary>Refers to a channel where only its admins post to its followers.</summary>
    BroadcastChannel,

    /// <summary>Refers to a membership space where members publish posts.</summary>
    Community,

    /// <summary>Refers to an ad anyone posts, with the deal made off the platform.</summary>
    ClassifiedListing,

    /// <summary>Refers to a seller's product card, bought on the platform.</summary>
    ProductListing,

    /// <summary>Refers to an event with its dates and place.</summary>
    EventListing
}
