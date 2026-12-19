using Shouldly;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Unit.Domain;

public sealed class AssignmentCodeCarryToYearTests
{
    [Theory]
    [InlineData("5 26 005", 2027, "5 27 005")]
    [InlineData("5 26 005 003", 2027, "5 27 005 003")]
    [InlineData("1000 26 001 002 004", 2027, "1000 27 001 002 004")]
    [InlineData("5 09 005", 2010, "5 10 005")]
    [InlineData("5 99 005", 2100, "5 00 005")]
    public void CarryToYear_SwapsOnlyTheYearSegment(string code, int newYear, string expected)
        => AssignmentCode.CarryToYear(code, newYear).ShouldBe(expected);

    [Fact]
    public void CarryToYear_Throws_WhenCodeHasNoYearSegment()
        => Should.Throw<ArgumentException>(() => AssignmentCode.CarryToYear("5", 2027));

    [Theory]
    [InlineData("5 27 013", "5 27", 13)]
    [InlineData("5 27 013 001", "5 27 013", 1)]
    [InlineData("1000 27 045 002 010", "1000 27 045 002", 10)]
    public void Parent_and_LastNumber_split_off_the_last_segment(string code, string parent, int last)
    {
        AssignmentCode.Parent(code).ShouldBe(parent);
        AssignmentCode.LastNumber(code).ShouldBe(last);
        AssignmentCode.Under(parent, last).ShouldBe(code);
    }

    [Fact]
    public void Under_pads_to_three_digits_as_generated_numbers_are()
        => AssignmentCode.Under("5 27 045", 4).ShouldBe("5 27 045 004");
}
