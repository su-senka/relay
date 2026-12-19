using System.Text;
using Shouldly;
using Relay.Core.Contracts.Email;

namespace Relay.Unit.Email;

public sealed class AllowListParserTests
{
    private static AllowListParser.Result Parse(string json) => AllowListParser.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Array_OfAddressesAndDomains_IsAccepted_TrimmedAndDeduplicated()
    {
        var result = Parse("""[" sam@example.com ", "@example.com", "SAM@example.com"]""");

        result.IsValid.ShouldBeTrue();
        result.Entries.ShouldBe(["sam@example.com", "@example.com"]);
    }

    [Fact]
    public void Object_WithAllowListProperty_IsAccepted()
    {
        Parse("""{"allowList": ["a@b.cz"]}""").Entries.ShouldBe(["a@b.cz"]);
    }

    [Fact]
    public void EmptyArray_IsValid_AndMeansNobody()
    {
        var result = Parse("[]");

        result.IsValid.ShouldBeTrue();
        result.Entries.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("\"a@b.cz\"")]
    [InlineData("""{"other": []}""")]
    [InlineData("""["a@b.cz", 5]""")]
    [InlineData("""["no-at-sign"]""")]
    [InlineData("""["@nodot"]""")]
    [InlineData("""["a@b.cz, c@d.cz"]""")]
    public void Malformed_IsRejected(string json)
    {
        var result = Parse(json);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void OversizedFile_IsRejected()
    {
        AllowListParser.Parse(new byte[AllowListParser.MaxBytes + 1]).IsValid.ShouldBeFalse();
    }
}
