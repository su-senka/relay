using Hangfire;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Comments.Commands.AddComment;
using Relay.Core.Features.Comments.Idempotency;
using Relay.Core.Features.Comments.Mapping;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Comments;

/// <summary>Initial_State made Comments.Text nvarchar(3000); the WidenCommentText migration widens it.</summary>
public sealed class CommentLengthTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Comments_Text_is_nvarchar_max_on_a_migrated_database()
    {
        await using var connection = new SqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS " +
                          "WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'Comments' AND COLUMN_NAME = 'Text'";
        (await cmd.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBe(-1);
    }

    [Fact]
    public async Task A_comment_of_9000_characters_is_added_and_read_back_whole()
    {
        var ct = TestContext.Current.CancellationToken;
        var author = Guid.NewGuid();
        int assignmentId;
        await using (var seed = CreateContext())
        {
            var department = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
            seed.Departments.Add(department);
            seed.People.Add(new Person { GUID = author });
            await seed.SaveChangesAsync(ct);
            var a = Assignment.Create(author, "1000 26 001", "", 2026, 1, null, null,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
            a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
            a.AssignCode("1000 26 001");
            a.SetPrimaryDepartment(department.Id);
            a.AddDepartment(department.Id);
            seed.Assignments.Add(a);
            await seed.SaveChangesAsync(ct);
            assignmentId = a.Id;
        }

        var text = "<p>" + new string('x', 9000) + "</p>";
        await using (var ctx = CreateContext())
        {
            var uow = Substitute.For<IUnitOfWork>();
            uow.CommentsRepository.Returns(new CommentsRepository(ctx));
            var handler = new AddCommentHandler(new CommentsMapper(), uow, Substitute.For<ICommentIdempotency>(),
                Substitute.For<IBackgroundJobClient>());
            var response = await handler.Handle(new AddCommentCommand(assignmentId, text, author.ToString()), ct);
            response.Created.ShouldBeTrue();
        }

        await using var read = CreateContext();
        var stored = await read.Comments.SingleAsync(ct);
        stored.Text.Length.ShouldBe(text.Length);
        stored.Text.ShouldBe(text);
    }
}
