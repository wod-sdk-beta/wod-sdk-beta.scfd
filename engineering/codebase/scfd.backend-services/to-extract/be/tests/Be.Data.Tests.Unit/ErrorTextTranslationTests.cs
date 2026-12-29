using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Localization;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Factories;

namespace Be.Data.Tests.Unit;

/// <summary>Pins declared error texts against the published error translation.</summary>
public sealed class ErrorTextTranslationTests
{
    private static readonly ErrorText TeaLimit = new("tea.limit", "Take at most {max} cups of {kind}.", new Dictionary<string, string>
    {
        ["ru"] = "Возьмите не больше {max, plural, one {# чашки} few {# чашек} many {# чашек} other {# чашки}}, сорт «{kind}».",
        ["uz"] = "{kind}dan ko'pi bilan {max} piyola oling.",
    });

    private static readonly ErrorText GreenTea = new("tea.green", "green tea", new Dictionary<string, string> { ["ru"] = "зелёный чай", ["uz"] = "ko'k choy" });

    private static readonly ErrorText NameLength = new("tea.name_length", "Use at most {MaxLength} characters.", new Dictionary<string, string>
    {
        ["ru"] = "Не больше {MaxLength} знаков.",
        ["uz"] = "Ko'pi bilan {MaxLength} ta belgi.",
    });

    [Fact]
    public void MetadataNames_ShouldBeThoseThePublishedPackageReads()
    {
        ErrorText.KeyMetadata.Should().Be(ErrorTranslationService.MessageKeyMetadata);
        ErrorText.ProblemExtensionsMetadata.Should().Be(AppErrorProblemDetailsFactory.ExtensionsMetadataKey);
    }

    [Theory]
    [InlineData("ru", "Возьмите не больше 21 чашки, сорт «зелёный чай».")]
    [InlineData("uz", "ko'k choydan ko'pi bilan 21 piyola oling.")]
    [InlineData("en", "Take at most 21 cups of green tea.")]
    public void AddErrorTexts_ShouldTranslateAnErrorAndItsArgument_WhenTheAssemblyDeclaresThem(string language, string expected)
    {
        using var services = Services();
        var error = TeaLimit.ToError(AppErrorType.Conflict, [("max", 21), ("kind", GreenTea)]);

        error.Message.Should().Be("Take at most 21 cups of green tea.");
        services.GetRequiredService<IErrorTranslationService>().Translate(Request(language), error).Should().Be(expected);
    }

    [Theory]
    [InlineData("{max}")]
    [InlineData("{max, plural, other {#}} {0} {{ # }")]
    [InlineData(null)]
    public void Translate_ShouldRepeatAnArgumentAsItIs_WhenTheCallerSentATemplate(string? kind)
    {
        using var services = Services();
        var error = TeaLimit.ToError(AppErrorType.Conflict, [("max", 2), ("kind", kind)]);
        var translation = services.GetRequiredService<IErrorTranslationService>();

        error.Message.Should().Be($"Take at most 2 cups of {kind}.");
        translation.Translate(Request("ru"), error).Should().Be($"Возьмите не больше 2 чашек, сорт «{kind}».");
        translation.Translate(Request("uz"), error).Should().Be($"{kind}dan ko'pi bilan 2 piyola oling.");
    }

    [Fact]
    public void AddErrorTexts_ShouldRegisterOnce_WhenTheAssemblyIsAddedAgain()
    {
        var services = new ServiceCollection();

        services.AddErrorTexts(typeof(ErrorTextTranslationTests).Assembly).AddErrorTexts(typeof(ErrorTextTranslationTests).Assembly, typeof(string).Assembly);

        services.Count(service => service.ServiceType == typeof(ErrorTextSpec)).Should().Be(2, "one per language");
    }

    [Theory]
    [InlineData("ru-x-invented", "ru")]
    [InlineData("uz-Cyrl", "uz")]
    [InlineData("de, uz;q=0.5, RU-ru;q=0.7", "ru")]
    [InlineData("rus, en-US, ru;q=0.5", null)]
    [InlineData("zz-abcdefgh, *", null)]
    [InlineData("not a language;;", null)]
    [InlineData("", null)]
    public void AddSupportedLanguageTranslation_ShouldAnswerOnlyASupportedCulture_WhateverTheCallerAsksFor(string wanted, string? expected)
    {
        using var services = new ServiceCollection()
            .AddSupportedLanguageTranslation()
            .ConfigureValidation(options =>
            {
                options.Translation.Enabled = true;
                options.Translation.SupportedCultures.AddRange(["en", "ru", "uz"]);
            })
            .BuildServiceProvider();
        var request = Request(wanted);

        // .NET keeps every culture for the life of the process, so none is made from the caller's tag.
        (services.GetRequiredService<IErrorTranslationService>().ResolveCulture(request)?.Name).Should().Be(expected);
        request.Features.Get<IRequestCultureFeature>()!.RequestCulture.UICulture.Name.Should().Be(expected ?? "en");
    }

    [Fact]
    public void WithText_ShouldGiveTheRuleItsKeyAndTranslation_WhenTheRuleBreaks()
    {
        using var services = Services();
        var failure = new FluentValidationAdapter<Tea>([new TeaValidator()]).Inspect(new Tea("green")).Should().ContainSingle().Subject;

        failure.Code.Should().Be("tea.name_length");
        failure.Message.Should().Be("Use at most 3 characters.");
        failure.Params.Should().Contain("MaxLength", 3);
        services.GetRequiredService<IErrorTranslationService>().Translate(Request("ru"), failure).Should().Be("Не больше 3 знаков.");
    }

    [Fact]
    public void AddValidatorTexts_ShouldLeaveTheFieldOut_WhenAStandardRuleBreaks()
    {
        using var services = Services();
        var failure = new FieldError { Property = "Kind", Code = "EnumValidator", Message = "'Kind' has a range of values which does not include '9'." };
        var translation = services.GetRequiredService<IErrorTranslationService>();

        translation.Translate(Request("ru"), failure).Should().Be("Выберите одно из допустимых значений.");
        translation.Translate(Request("uz"), failure).Should().Be("Ruxsat etilgan qiymatlardan birini tanlang.");
        translation.Translate(Request("en"), failure).Should().Be(failure.Message);
    }

    [Fact]
    public void ValidatorTexts_ShouldCoverTheSameRealCodesByTheirOperands_InBothLanguages()
    {
        var english = CultureInfo.GetCultureInfo("en");
        ValidatorTextConstants.Uzbek.Keys.Should().BeEquivalentTo(ValidatorTextConstants.Russian.Keys);

        foreach (var (code, template) in ValidatorTextConstants.Russian.Concat(ValidatorTextConstants.Uzbek))
        {
            // The enum rule over names has no text of its own in every version, so its operands cannot be compared.
            var standard = code switch
            {
                TextValidationExtensions.StorableTextCode => "Supply text without a NUL or an unpaired surrogate.",
                CollectionValidationExtensions.MaximumCountCode => "Send {MaxCount} items or fewer.",
                _ => ValidatorOptions.Global.LanguageManager.GetString(code, english),
            };
            if (code != "StringEnumValidator")
                standard.Should().NotBeNullOrEmpty($"{code} is a standard code");

            foreach (Match operand in Regex.Matches(template, @"\{([A-Z]\w+)"))
                standard.Should().Contain("{" + operand.Groups[1].Value, $"{code} publishes the operand");
        }
    }

    [Theory]
    [InlineData(1, "Введите не больше 1 символа.")]
    [InlineData(200, "Введите не больше 200 символов.")]
    public void ValidatorTexts_ShouldDeclineTheCount_InRussian(int maxLength, string expected)
    {
        MessageTemplateMapper.TryFormat(ValidatorTextConstants.Russian["MaximumLengthValidator"], new Dictionary<string, object?> { ["MaxLength"] = maxLength },
            CultureInfo.GetCultureInfo("ru"), out var message).Should().BeTrue();

        message.Should().Be(expected);
    }

    private static ServiceProvider Services() => new ServiceCollection()
        .AddErrorTranslation()
        .AddErrorTexts(typeof(ErrorTextTranslationTests).Assembly)
        .AddValidatorTexts()
        .ConfigureValidation(options => options.Translation.Enabled = true)
        .BuildServiceProvider();

    private static DefaultHttpContext Request(string language)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = language;
        return context;
    }

    private sealed record Tea(string Name);

    private sealed class TeaValidator : AbstractValidator<Tea>
    {
        public TeaValidator()
        {
            RuleFor(tea => tea.Name).MaximumLength(3).WithText(NameLength);
        }
    }
}
