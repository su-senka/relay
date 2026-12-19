using FluentValidation;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Queries;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

namespace Relay.Unit.Assignments;

/// <summary>PERF-04: list paging is bounded, and the code search needs a term and a small amount.</summary>
public sealed class ListPagingValidatorTests
{
    private static ListAssignmentsRequest Req(int skip, int take) => new() { Skip = skip, Take = take };
    private static ListPersonalAssingmentsRequest Personal(int skip, int take) => new() { Skip = skip, Take = take };

    public static TheoryData<int, int, bool> Cases => new()
    {
        { -1, 50, false }, { 0, 0, false }, { 0, -1, false }, { 0, 10_001, false },
        { 0, 50, true }, { 0, 1, true }, { 0, 10_000, true }, { 5_000, 50, true },
    };

    [Theory, MemberData(nameof(Cases))]
    public void The_list_queries_bound_skip_and_take(int skip, int take, bool valid)
    {
        new ListAssignmentsQueryValidator().Validate(new ListAssignmentsQuery(Req(skip, take))).IsValid.ShouldBe(valid);
        new ListAssignmentsTreeQueryValidator().Validate(new ListAssignmentsTreeQuery(Req(skip, take))).IsValid.ShouldBe(valid);
        new ListPersonalAssignmentsQueryValidator().Validate(new ListPersonalAssignmentsQuery(Personal(skip, take))).IsValid.ShouldBe(valid);
        new ListPersonalAssignmentsTreeQueryValidator().Validate(new ListPersonalAssignmentsTreeQuery(Personal(skip, take))).IsValid.ShouldBe(valid);
        new GetPagedAttachmentsQueryValidator()
            .Validate(new GetPagedAttachmentsQuery(new AttachmentGridFiltersBo { Year = 2026, Skip = skip, Take = take })).IsValid.ShouldBe(valid);
    }

    [Theory]
    [InlineData(1999, null, true)]
    [InlineData(2026, 3, true)]
    [InlineData(1800, null, false)]
    [InlineData(2101, null, false)]
    [InlineData(0, null, false)]
    [InlineData(2026, 0, false)]
    [InlineData(2026, -4, false)]
    public void The_attachment_list_needs_a_sane_year_and_a_positive_department_when_given(int year, int? departmentId, bool valid)
        => new GetPagedAttachmentsQueryValidator()
            .Validate(new GetPagedAttachmentsQuery(new AttachmentGridFiltersBo { Year = year, DepartmentId = departmentId, Take = 50 }))
            .IsValid.ShouldBe(valid);

    [Fact]
    public void The_attachment_query_still_needs_filters()
        => new GetPagedAttachmentsQueryValidator().Validate(new GetPagedAttachmentsQuery(null!)).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("2", 50, false)]
    [InlineData(" 2 ", 50, false)]
    [InlineData("", 50, false)]
    [InlineData("26", 50, true)]
    [InlineData("10 26", 50, true)]
    [InlineData("26", 0, false)]
    [InlineData("26", 51, false)]
    [InlineData("26", 1, true)]
    public void The_code_search_needs_two_characters_and_an_amount_of_1_to_50(string term, int amount, bool valid)
        => new SearchPrimaryByCodeQueryValidator().Validate(new SearchPrimaryByCodeQuery(term, amount)).IsValid.ShouldBe(valid);
}
