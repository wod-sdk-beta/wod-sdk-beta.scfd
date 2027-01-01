using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the errors of subscriptions that more than one form or method returns.</summary>
public static class SubscriptionErrors
{
    /// <summary>Creates the error for a declaration that is not there.</summary>
    public static AppError DeclarationRequired()
    {
        return SubscriptionErrorTexts.DeclarationRequired.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a selector change that is not there.</summary>
    public static AppError SelectorRequired()
    {
        return SubscriptionErrorTexts.SelectorRequired.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a preview that is not there.</summary>
    public static AppError PreviewSelectorRequired()
    {
        return SubscriptionErrorTexts.PreviewSelectorRequired.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a subscription that is unknown, or that the caller cannot see.</summary>
    public static AppError NotFound()
    {
        return SubscriptionErrorTexts.NotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a tenant the caller cannot act for.</summary>
    public static AppError TenantNotFound()
    {
        return SubscriptionErrorTexts.TenantNotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a tenant that is missing or suspended.</summary>
    public static AppError TenantInactive()
    {
        return SubscriptionErrorTexts.TenantInactive.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a channel's pipeline that does not exist.</summary>
    public static AppError PipelineNotFound()
    {
        return SubscriptionErrorTexts.PipelineNotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a channel the tenant already has.</summary>
    public static AppError ChannelTaken()
    {
        return SubscriptionErrorTexts.ChannelTaken.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a name another subscription of the tenant holds.</summary>
    /// <param name="name">The taken name.</param>
    public static AppError NameTaken(string name)
    {
        return SubscriptionErrorTexts.NameTaken.ToError(AppErrorType.Conflict, [("name", name)]);
    }

    /// <summary>Creates the error for a selector change of a channel subscription.</summary>
    public static AppError NotASelector()
    {
        return SubscriptionErrorTexts.NotASelector.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a selector change of an archived subscription.</summary>
    public static AppError ArchivedSelectorLocked()
    {
        return SubscriptionErrorTexts.ArchivedSelectorLocked.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a state change of an archived subscription.</summary>
    public static AppError ArchivedIsFinal()
    {
        return SubscriptionErrorTexts.ArchivedIsFinal.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a change window with more new posts than one change judges.</summary>
    public static AppError WindowTooLarge()
    {
        return SubscriptionErrorTexts.WindowTooLarge.ToError(
            AppErrorType.Validation,
            [("max", SelectorRules.MaxWindowPosts)]);
    }

    /// <summary>Creates the error for a domain key that is no active node of the taxonomy.</summary>
    /// <param name="key">The unknown key.</param>
    public static AppError TaxonomyNodeInactive(string key)
    {
        return SubscriptionErrorTexts.TaxonomyNodeInactive.ToError(AppErrorType.Validation, [("key", key)]);
    }

    /// <summary>Creates the error for a content publisher that does not exist.</summary>
    /// <param name="id">The identifier no content publisher has.</param>
    public static AppError ContentPublisherUnknown(Guid id)
    {
        return SubscriptionErrorTexts.ContentPublisherUnknown.ToError(AppErrorType.Validation, [("id", id)]);
    }

    /// <summary>Creates the error for a content source that does not exist.</summary>
    /// <param name="id">The identifier no content source has.</param>
    public static AppError ContentSourceUnknown(Guid id)
    {
        return SubscriptionErrorTexts.ContentSourceUnknown.ToError(AppErrorType.Validation, [("id", id)]);
    }

    /// <summary>Creates the error for a pipeline that does not exist.</summary>
    /// <param name="id">The identifier no pipeline has.</param>
    public static AppError PipelineUnknown(Guid id)
    {
        return SubscriptionErrorTexts.PipelineUnknown.ToError(AppErrorType.Validation, [("id", id)]);
    }
}
