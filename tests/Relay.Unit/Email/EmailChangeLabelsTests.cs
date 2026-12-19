using Shouldly;
using Relay.Core.Extensions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Email;

public sealed class EmailChangeLabelsTests
{
    [Theory]
    [InlineData("1000 26 183", "1000 26 183")]
    [InlineData(" 1000 26 001 002 ", "1000 26 001 002")]
    [InlineData("26001002004", "26 001 002 004")]
    public void SeparateCodeForView_DoesNotRegroupStoredCodes(string code, string expected) =>
        code.SeparateCodeForView().ShouldBe(expected);

    [Fact]
    public void Value_FormatsStateDatesPercentAndEmpty()
    {
        EmailChangeLabels.Value(AuditFieldKeys.State, "InReview", null).ShouldBe("In review");
        EmailChangeLabels.Value(AuditFieldKeys.DateOfExpectedCompletion, "2027-01-15T00:00:00.0000000", null).ShouldBe("15 Jan 2027");
        EmailChangeLabels.Value(AuditFieldKeys.PercentFinished, "40", null).ShouldBe("40 %");
        EmailChangeLabels.Value(AuditFieldKeys.Category, null, null).ShouldBe("–");
        EmailChangeLabels.Value("Coworking", "66666666-6666-6666-6666-666666666666", "Alfa Tester 01").ShouldBe("Alfa Tester 01");
    }

    [Fact]
    public void Field_NamesThePeopleAsTheWebDoes()
    {
        EmailChangeLabels.Field("Solver").ShouldBe("Solver");
        EmailChangeLabels.Field(AuditFieldKeys.Responsible).ShouldBe("Responsible");
        EmailChangeLabels.Field(AuditFieldKeys.Owner).ShouldBe("Responsible");
        EmailChangeLabels.Field("Informed").ShouldBe("Informed");
        EmailChangeLabels.Field(AuditFieldKeys.Description).ShouldBe("Description");
    }
}
