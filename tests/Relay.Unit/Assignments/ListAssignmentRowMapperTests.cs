using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Queries.ListAssignments;

namespace Relay.Unit.Assignments;

/// <summary>A page of list rows: its people in one AD call, and no description to carry.</summary>
public sealed class ListAssignmentRowMapperTests
{
    private readonly IPeopleDirectory _ad = Substitute.For<IPeopleDirectory>();

    private static DirectoryPerson Person(Guid guid, string name) =>
        new() { DisplayName = name, Guid = guid.ToString(), Email = $"{name}@example.cz", Username = name };

    private static Assignment Row(string name, Guid responsible, Guid solver)
    {
        var assignment = Assignment.Create(responsible, name, "<p>Long description</p>", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, new DateTime(2026, 1, 1));
        assignment.AddParticipant(solver, Relationship.Solver);
        return assignment;
    }

    [Fact]
    public async Task A_page_asks_ad_for_its_people_once_and_rows_carry_no_description()
    {
        var jordan = Guid.NewGuid();
        var sam = Guid.NewGuid();
        var rows = new[] { Row("First", jordan, sam), Row("Second", sam, jordan) };
        _ad.GetPeopleAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns([Person(jordan, "Jordan"), Person(sam, "Sam")]);

        var mapper = await ListAssignmentRowMapper.ForRowsAsync(_ad, rows);
        var mapped = await Task.WhenAll(rows.Select(r => mapper.MapAsync(r, hasChildren: false)));

        await _ad.Received(1).GetPeopleAsync(Arg.Is<IReadOnlyCollection<Guid>>(g => g.Count == 2));
        await _ad.DidNotReceive().GetPersonAsync(Arg.Any<Guid>());
        mapped[0].SolverList.Single().DisplayName.ShouldBe("Sam");
        mapped[1].Responsible!.DisplayName.ShouldBe("Sam");
        mapped.ShouldAllBe(r => r.Description == string.Empty);
    }

    [Fact]
    public async Task Someone_the_batch_did_not_bring_is_asked_for_alone()
    {
        var jordan = Guid.NewGuid();
        var gone = Guid.NewGuid();
        var row = Row("Task", jordan, gone);
        _ad.GetPeopleAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns([Person(jordan, "Jordan")]);
        _ad.GetPersonAsync(gone).Returns(Person(gone, "Former"));

        var mapper = await ListAssignmentRowMapper.ForRowsAsync(_ad, [row]);
        var mapped = await mapper.MapAsync(row, hasChildren: false);

        mapped.SolverList.Single().DisplayName.ShouldBe("Former");
        await _ad.Received(1).GetPersonAsync(gone);
    }
}
