using System.Collections.Frozen;

namespace WoD.Sdk.Beta.Be.Web.ErrorTranslation;

/// <summary>Holds the text of each standard validator code, by the operands the validator publishes.</summary>
/// <remarks>No text names the field: its label is English, and the client shows the text beside the field.</remarks>
public static class ValidatorTextConstants
{
    /// <summary>Holds the Russian texts by validator code.</summary>
    public static readonly FrozenDictionary<string, string> Russian = new Dictionary<string, string>
    {
        ["NotEmptyValidator"] = "Заполните это поле.",
        ["NotNullValidator"] = "Укажите значение.",
        ["EmptyValidator"] = "Оставьте это поле пустым.",
        ["NullValidator"] = "Оставьте это поле пустым.",
        ["EqualValidator"] = "Значение должно быть равно «{ComparisonValue}».",
        ["NotEqualValidator"] = "Значение не должно быть равно «{ComparisonValue}».",
        ["GreaterThanValidator"] = "Укажите значение больше {ComparisonValue}.",
        ["GreaterThanOrEqualValidator"] = "Укажите значение не меньше {ComparisonValue}.",
        ["LessThanValidator"] = "Укажите значение меньше {ComparisonValue}.",
        ["LessThanOrEqualValidator"] = "Укажите значение не больше {ComparisonValue}.",
        ["InclusiveBetweenValidator"] = "Укажите значение от {From} до {To}.",
        ["ExclusiveBetweenValidator"] = "Укажите значение больше {From} и меньше {To}.",
        ["LengthValidator"] =
            "Введите от {MinLength} до {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        ["MinimumLengthValidator"] = "Введите не меньше {MinLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        ["MaximumLengthValidator"] = "Введите не больше {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        ["ExactLengthValidator"] = "Введите ровно {MaxLength, plural, one {# символ} few {# символа} many {# символов} other {# символа}}.",
        ["RegularExpressionValidator"] = "Неверный формат.",
        ["EmailValidator"] = "Укажите адрес электронной почты.",
        ["CreditCardValidator"] = "Неверный номер карты.",
        ["EnumValidator"] = "Выберите одно из допустимых значений.",
        ["StringEnumValidator"] = "Выберите одно из допустимых значений.",
        ["PredicateValidator"] = "Недопустимое значение.",
        ["AsyncPredicateValidator"] = "Недопустимое значение.",
        ["StorableTextValidator"] = "Уберите из текста недопустимые символы.",
        ["MaximumCountValidator"] = "Отправьте не больше {MaxCount, plural, one {# элемента} few {# элементов} many {# элементов} other {# элемента}}.",
        ["ScalePrecisionValidator"] =
            "Укажите не больше {ExpectedPrecision, plural, one {# цифры} few {# цифр} many {# цифр} other {# цифры}}, после запятой — не больше {ExpectedScale}.",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Holds the Uzbek texts by validator code, in Latin script.</summary>
    public static readonly FrozenDictionary<string, string> Uzbek = new Dictionary<string, string>
    {
        ["NotEmptyValidator"] = "Bu maydonni to'ldiring.",
        ["NotNullValidator"] = "Qiymatni kiriting.",
        ["EmptyValidator"] = "Bu maydonni bo'sh qoldiring.",
        ["NullValidator"] = "Bu maydonni bo'sh qoldiring.",
        ["EqualValidator"] = "Qiymat «{ComparisonValue}» ga teng bo'lishi kerak.",
        ["NotEqualValidator"] = "Qiymat «{ComparisonValue}» ga teng bo'lmasligi kerak.",
        ["GreaterThanValidator"] = "{ComparisonValue} dan katta qiymat kiriting.",
        ["GreaterThanOrEqualValidator"] = "{ComparisonValue} yoki undan katta qiymat kiriting.",
        ["LessThanValidator"] = "{ComparisonValue} dan kichik qiymat kiriting.",
        ["LessThanOrEqualValidator"] = "{ComparisonValue} yoki undan kichik qiymat kiriting.",
        ["InclusiveBetweenValidator"] = "{From} dan {To} gacha qiymat kiriting.",
        ["ExclusiveBetweenValidator"] = "{From} dan katta va {To} dan kichik qiymat kiriting.",
        ["LengthValidator"] = "{MinLength} tadan {MaxLength} tagacha belgi kiriting.",
        ["MinimumLengthValidator"] = "Kamida {MinLength} ta belgi kiriting.",
        ["MaximumLengthValidator"] = "Ko'pi bilan {MaxLength} ta belgi kiriting.",
        ["ExactLengthValidator"] = "Aynan {MaxLength} ta belgi kiriting.",
        ["RegularExpressionValidator"] = "Format noto'g'ri.",
        ["EmailValidator"] = "Elektron pochta manzilini kiriting.",
        ["CreditCardValidator"] = "Karta raqami noto'g'ri.",
        ["EnumValidator"] = "Ruxsat etilgan qiymatlardan birini tanlang.",
        ["StringEnumValidator"] = "Ruxsat etilgan qiymatlardan birini tanlang.",
        ["PredicateValidator"] = "Qiymat noto'g'ri.",
        ["AsyncPredicateValidator"] = "Qiymat noto'g'ri.",
        ["StorableTextValidator"] = "Matndan ruxsat etilmagan belgilarni olib tashlang.",
        ["MaximumCountValidator"] = "Ko'pi bilan {MaxCount} ta element yuboring.",
        ["ScalePrecisionValidator"] = "Ko'pi bilan {ExpectedPrecision} ta raqam kiriting, verguldan keyin ko'pi bilan {ExpectedScale} ta.",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
