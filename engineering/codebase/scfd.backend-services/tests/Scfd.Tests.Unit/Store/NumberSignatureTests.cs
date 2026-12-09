using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Unit.Store;

/// <summary>The duplicate-matching signature stored in <c>num_sig</c>, which must not move when a hashed member is
/// renamed.</summary>
public sealed class NumberSignatureTests
{
    [Fact]
    public void NumberSignature_ShouldHashTheKeyNamesStoredSignaturesWereTakenFrom()
    {
        var envelope = new PostEnvelope
        {
            Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" },
            Dates = [new PostDate { RoleType = DateRoleType.Deadline, Value = "--03-14", PrecisionLevel = DatePrecisionLevel.Day, IsYearInferred = true }],
            Prices = [new PostPrice { Amount = 100, Currency = "USD", IsNegotiable = true }],
        };
        const string hashed = """{"dates":[{"roleType":"deadline","value":"--03-14","precisionLevel":"day","yearInferred":true}],"prices":[{"amount":100,"currency":"USD","negotiable":true,"free":false,"roleType":"listed"}]}""";

        ModulePostBroker.NumberSignature(envelope).Should().Equal(MD5.HashData(Encoding.UTF8.GetBytes(hashed)));
    }
}
