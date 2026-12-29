using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Holds the texts of <see cref="RegistrationErrors"/>.</summary>
public static class RegistrationErrorTexts
{
    /// <summary>Holds the text for an unknown tenant.</summary>
    public static readonly ErrorText TenantNotFound = ScfdErrorText.Of("tenants.not_found",
        en: "No tenant has the id {tenantId}.",
        ru: "Рабочее пространство с идентификатором {tenantId} не найдено.",
        uz: "{tenantId} identifikatorli ish maydoni topilmadi.");

    /// <summary>Holds the text for a slug another tenant holds.</summary>
    public static readonly ErrorText TenantSlugTaken = ScfdErrorText.Of("tenants.slug_taken",
        en: "A tenant with the slug '{slug}' exists.",
        ru: "Рабочее пространство с кодом «{slug}» уже есть.",
        uz: "«{slug}» kodli ish maydoni allaqachon bor.");

    /// <summary>Holds the text for a slug of other characters than a slug takes.</summary>
    public static readonly ErrorText TenantSlugMalformed = ScfdErrorText.Of("tenants.slug_malformed",
        en: "The slug takes lowercase letters, digits and inner hyphens.",
        ru: "Код состоит из строчных латинских букв, цифр и дефисов между ними.",
        uz: "Kod kichik lotin harflari, raqamlar va ular orasidagi defislardan iborat bo'ladi.");

    /// <summary>Holds the text for a key without a scope.</summary>
    public static readonly ErrorText ApiKeyScopesMissing = ScfdErrorText.Of("api_keys.scopes_missing",
        en: "An API key must grant at least one scope.",
        ru: "Выберите хотя бы одно право для ключа API.",
        uz: "API kaliti uchun kamida bitta huquqni tanlang.");

    /// <summary>Holds the text for a scope of the operator key.</summary>
    public static readonly ErrorText ApiKeyScopeOperator = ScfdErrorText.Of("api_keys.scope_operator",
        en: "The scope '{Scope}' belongs to the operator key and is never issued to a tenant.",
        ru: "Право «{Scope}» есть только у ключа оператора, рабочему пространству его не выдают.",
        uz: "«{Scope}» huquqi faqat operator kalitida bo'ladi, ish maydoniga berilmaydi.");

    /// <summary>Holds the text for an unknown scope.</summary>
    public static readonly ErrorText ApiKeyScopeUnknown = ScfdErrorText.Of("api_keys.scope_unknown",
        en: "The scope '{Scope}' is not an SCFD scope.",
        ru: "Права «{Scope}» в SCFD нет.",
        uz: "SCFDda «{Scope}» huquqi yo'q.");

    /// <summary>Holds the text for an expiry that has passed.</summary>
    public static readonly ErrorText ApiKeyExpiryPassed = ScfdErrorText.Of("api_keys.expiry_passed",
        en: "An API key must expire in the future.",
        ru: "Срок действия ключа API должен быть в будущем.",
        uz: "API kalitining amal qilish muddati kelajakda bo'lishi kerak.");

    /// <summary>Holds the text for an unknown API key.</summary>
    public static readonly ErrorText ApiKeyNotFound = ScfdErrorText.Of("api_keys.not_found",
        en: "No API key has the id {keyId}.",
        ru: "Ключ API с идентификатором {keyId} не найден.",
        uz: "{keyId} identifikatorli API kaliti topilmadi.");

    /// <summary>Holds the text for an unknown content source.</summary>
    public static readonly ErrorText ContentSourceNotFound = ScfdErrorText.Of("content_sources.not_found",
        en: "No content source has the id {contentSourceId}.",
        ru: "Источник с идентификатором {contentSourceId} не найден.",
        uz: "{contentSourceId} identifikatorli manba topilmadi.");

    /// <summary>Holds the text for a content source key another content source holds.</summary>
    public static readonly ErrorText ContentSourceExists = ScfdErrorText.Of("content_sources.key_taken",
        en: "The pool already has a content source with the key '{key}'.",
        ru: "Источник с ключом «{key}» уже добавлен.",
        uz: "«{key}» kalitli manba allaqachon qo'shilgan.");

    /// <summary>Holds the text for an address another content source of the same type reads.</summary>
    public static readonly ErrorText ContentSourceAddressTaken = ScfdErrorText.Of("content_sources.address_taken",
        en: "The pool already has a {platformInstanceType} content source at '{url}'.",
        ru: "Источник ({platformInstanceType}) с адресом «{url}» уже добавлен.",
        uz: "«{url}» manzilli manba ({platformInstanceType}) allaqachon qo'shilgan.");

    /// <summary>Holds the word for a source that is a website, on no named platform.</summary>
    public static readonly ErrorText Website = ScfdErrorText.Of("content_sources.website", en: "Other", ru: "сайт", uz: "sayt");

    /// <summary>Holds the text for a publisher name another publisher holds.</summary>
    public static readonly ErrorText ContentPublisherNameTaken = ScfdErrorText.Of("content_publishers.name_taken",
        en: "The publisher name '{name}' belongs to the publisher '{holderKey}'; the key '{key}' cannot take it.",
        ru: "Название «{name}» уже занято издателем «{holderKey}», издатель «{key}» не может его взять.",
        uz: "«{name}» nomi «{holderKey}» noshiriga tegishli, uni «{key}» noshiri ololmaydi.");

    /// <summary>Holds the text for an unknown pipeline.</summary>
    public static readonly ErrorText PipelineNotFound = ScfdErrorText.Of("pipelines.not_found",
        en: "No pipeline has the id {pipelineId}.",
        ru: "Конвейер с идентификатором {pipelineId} не найден.",
        uz: "{pipelineId} identifikatorli konveyer topilmadi.");

    /// <summary>Holds the text for a pipeline identity that exists.</summary>
    public static readonly ErrorText PipelineExists = ScfdErrorText.Of("pipelines.scope_taken",
        en: "A pipeline over this content source with the scope '{scopeKey}' exists; join it instead.",
        ru: "У этого источника уже есть конвейер с областью «{scopeKey}»; используйте его.",
        uz: "Bu manbada «{scopeKey}» qamrovli konveyer allaqachon bor, undan foydalaning.");

    /// <summary>Holds the text for an update that moves a planned pipeline to another scope.</summary>
    public static readonly ErrorText PipelineScopePlanned = ScfdErrorText.Of("pipelines.scope_planned",
        en: "The source's plan sets the scope of the target '{targetKey}'; change its URL in the plan.",
        ru: "Область раздела «{targetKey}» задана планом источника; измените её адрес в плане.",
        uz: "«{targetKey}» bo'limining qamrovini manba rejasi belgilaydi; manzilini rejada o'zgartiring.");
}
