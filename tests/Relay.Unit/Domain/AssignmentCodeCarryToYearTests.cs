using Shouldly;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Unit.Domain;

public sealed class AssignmentCodeCarryToYearTests
{
    [Theory]
    [InlineData("5 26 005", 2027, "5 27 005")]
    [InlineData("5 26 005 003", 2027, "5 27 005 003")]
    [InlineData("3255 26 001 002 004", 2027, "3255 27 001 002 004")]
    [InlineData("5 09 005", 2010, "5 10 005")]
    [InlineData("5 99 005", 2100, "5 00 005")]
    public void CarryToYear_SwapsOnlyTheYearSegment(string code, int newYear, string expected)
        => AssignmentCode.CarryToYear(code, newYear).ShouldBe(expected);

    [Fact]
    public void CarryToYear_Throws_WhenCodeHasNoYearSegment()
        => Should.Throw<ArgumentException>(() => AssignmentCode.CarryToYear("5", 2027));
}
