using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Refs;

namespace Relay.Unit.Security;

/// <summary>References are rewritten on save from live data.</summary>
public sealed class RichRefNormalizerTests
{
    private static readonly Guid Sam = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid Gone = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid Author = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private const int OwnDepartment = 10;

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly RichRefNormalizer _normalizer;

    public RichRefNormalizerTests()
    {
        var visibility = Substitute.For<IAssignmentVisibilityResolver>();
        visibility.ForCallerAsync(Arg.Any<CancellationToken>())
            .Returns(new AssignmentVisibilityContext(AssignmentViewer.Anonymous, [], []));

        // The author may open 5 (number 26 001 004, their department) and 7 (another department's); 6 is hidden or deleted.
        _uow.AssignmentRepository.GetAssignmentRefsAsync(
                Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<AssignmentVisibilityContext>(), Arg.Any<CancellationToken>(), Arg.Any<IReadOnlySet<int>?>())
            .Returns(ci =>
            {
                var departments = ci.ArgAt<IReadOnlySet<int>?>(3);
                return ci.Arg<IReadOnlyCollection<int>>()
                    .Where(id => id == 5 || (id == 7 && (departments is null || departments.Contains(20))))
                    .Select(id => new AssignmentRefRow(id, "26001004", "Inputs", State.Ongoing, DateTime.Today, false, [], null)).ToList();
            });

        var scope = Substitute.For<IRefScope>();
        scope.ReferenceableDepartmentIdsAsync(null, Arg.Any<CancellationToken>()).Returns(new HashSet<int> { OwnDepartment });

        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Author.ToString())], "test")));

        _normalizer = new RichRefNormalizer(_uow, visibility, scope, current, new Directory(), new PersonsMapper());
    }

    private Task<string> Normalize(string html) => _normalizer.NormalizeAsync(RichHtmlPolicy.Sanitize(html), 1, CancellationToken.None);

    [Fact]
    public async Task A_task_the_author_may_open_reads_its_current_number()
        => (await Normalize("<p><span data-ref=\"assignment\" data-id=\"5\">#lie</span></p>"))
            .ShouldBe("<p><span data-ref=\"assignment\" data-id=\"5\">#26 001 004</span></p>");

    [Fact]
    public async Task A_task_the_author_may_not_open_becomes_plain_text()
        => (await Normalize("<p>see <span data-ref=\"assignment\" data-id=\"6\">#26 666 · Secret</span></p>"))
            .ShouldBe("<p>see #?</p>");

    [Fact]
    public async Task A_task_of_a_department_the_author_does_not_act_for_becomes_plain_text()
        => (await Normalize("<p><span data-ref=\"assignment\" data-id=\"7\">#x</span></p>")).ShouldBe("<p>#?</p>");

    [Fact]
    public async Task The_task_the_text_belongs_to_becomes_plain_text()
        => (await _normalizer.NormalizeAsync(RichHtmlPolicy.Sanitize("<p><span data-ref=\"assignment\" data-id=\"5\">#x</span></p>"), 5, CancellationToken.None))
            .ShouldBe("<p>#?</p>");

    [Fact]
    public async Task A_mention_of_the_author_is_left_as_plain_text()
        => (await Normalize($"<p><span data-ref=\"person\" data-id=\"{Author}\">@Me</span> and <span data-ref=\"person\" data-id=\"{Sam}\">@J</span></p>"))
            .ShouldBe($"<p>@Me and <span data-ref=\"person\" data-id=\"{Sam}\">@Sam Carter</span></p>");

    [Fact]
    public async Task A_known_person_reads_their_current_name()
        => (await Normalize($"<p><span data-ref=\"person\" data-id=\"{Sam.ToString().ToUpperInvariant()}\">@Someone else</span></p>"))
            .ShouldBe($"<p><span data-ref=\"person\" data-id=\"{Sam}\">@Sam Carter</span></p>");

    [Fact]
    public async Task An_unknown_person_is_left_as_plain_text()
        => (await Normalize($"<p><span data-ref=\"person\" data-id=\"{Gone}\">@Gone</span></p>")).ShouldBe("<p>@Gone</p>");

    [Fact]
    public async Task From_the_51st_reference_on_only_the_text_stays()
    {
        var html = string.Concat(Enumerable.Repeat("<span data-ref=\"assignment\" data-id=\"5\">#x</span> ", 51));

        var result = await Normalize($"<p>{html}</p>");

        result.Split("data-ref").Length.ShouldBe(51);
        result.ShouldEndWith("<span>#x</span> </p>");
    }

    [Fact]
    public async Task Text_without_references_is_unchanged_and_costs_no_query()
    {
        const string html = "<p>a <span data-color=\"red\">b</span> <strong>c</strong></p>";

        (await Normalize(html)).ShouldBe(html);
        await _uow.AssignmentRepository.DidNotReceiveWithAnyArgs().GetAssignmentRefsAsync(default!, default!, default, default);
    }

    [Fact]
    public void PersonGuids_reads_the_mentioned_people_once_each_in_order()
        => RichRefs.PersonGuids(
                $"<p><span data-ref=\"person\" data-id=\"{Gone}\">@A</span> <span data-ref=\"assignment\" data-id=\"5\">#1</span> " +
                $"<span data-ref=\"person\" data-id=\"{Sam}\">@B</span> <span data-ref=\"person\" data-id=\"{Gone}\">@A</span></p>")
            .ShouldBe([Gone, Sam]);

    [Fact]
    public void PersonGuids_of_plain_text_is_empty() => RichRefs.PersonGuids("<p>@Sam</p>").ShouldBeEmpty();

    /// <summary>Sam is in the directory; anyone else is "not found", as the real service answers.</summary>
    private sealed class Directory : IPeopleDirectory
    {
        public Task<IEnumerable<DirectoryPerson>> SearchAsync(string nameQuery, int maxTake, int departmentCode)
            => Task.FromResult(Enumerable.Empty<DirectoryPerson>());

        public Task<DirectoryPerson> GetPersonAsync(Guid guid) => Task.FromResult(guid == Sam
            ? new DirectoryPerson { Guid = Sam.ToString(), DisplayName = "Sam Carter", Email = "sam@example.com" }
            : DirectoryPerson.NotFound(guid));

        public void Invalidate(Guid guid) { }
    }
}
