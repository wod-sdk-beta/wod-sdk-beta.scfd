using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Unit.Store;

/// <summary>The <c>num_sig</c> duplicate signature, which must not move when a hashed member is renamed.</summary>
public sealed class NumberSignatureTests
{
    [Fact]
    public void NumberSignature_ShouldHashTheKeyNamesStoredSignaturesWereTakenFrom()
    {
        var envelope = new PostEnvelope
        {
            Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" },
            Dates = [new PostDate { RoleType = DateRoleType.Deadline, Value = "--03-14", PrecisionLevel = DatePrecisionLevel.Day, CertaintyType = DateCertaintyType.Stated, IsYearInferred = true }],
            Prices = [new PostPrice { Amount = 100, Currency = "USD", IsNegotiable = true }],
        };
        const string hashed = """{"dates":[{"role":"deadline","value":"--03-14","precision":"day","yearInferred":true,"certainty":"stated"}],"prices":[{"amount":100,"currency":"USD","negotiable":true,"free":false,"role":"listed"}]}""";

        ModulePostBroker.NumberSignature(envelope).Should().Equal(MD5.HashData(Encoding.UTF8.GetBytes(hashed)));
    }
}
