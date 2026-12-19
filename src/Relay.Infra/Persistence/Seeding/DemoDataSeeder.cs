using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Seeding;

public static class DemoDataSeeder
{
    // The fixed people are Keycloak users of the dev realm (src/Relay.AppHost/Realms): same ids.
    public static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid MemberId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SolverId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid CoworkerId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid ManagerId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private static readonly Guid[] UserIds =
    [
        Guid.Parse("66666666-6666-6666-6666-666666666666"),
        Guid.Parse("77777777-7777-7777-7777-777777777777"),
        Guid.Parse("88888888-8888-8888-8888-888888888888"),
        Guid.Parse("99999999-9999-9999-9999-999999999999"),
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
        Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
        Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"),
        Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
    ];

    // People who never sign in: they fill lists and pickers. Not in the realm.
    private const int RandomPeopleCount = 40;

    public static async Task SeedAsync(RelayContext context, ILogger logger, CancellationToken ct = default)
    {
        if (await context.People.AnyAsync(ct))
        {
            logger.LogInformation("Demo seed skipped: database already contains people.");
            return;
        }

        var year = DateTime.UtcNow.Year;
        var yy = (year % 100).ToString("D2");

        var finance = new Department
        {
            Code = 1000,
            DepartmentName = "Finance",
            Abbreviation = "FIN",
            Configuration = new Configuration()
        };
        var operations = new Department
        {
            Code = 2000,
            DepartmentName = "Operations",
            Abbreviation = "OPS",
            Configuration = new Configuration()
        };

        var admin = DemoPerson(AdminId, "Demo Admin", "admin", finance);
        var member = DemoPerson(MemberId, "Demo Member", "member", operations);
        var solver = DemoPerson(SolverId, "Demo Solver", "solver", finance);
        var coworker = DemoPerson(CoworkerId, "Demo Coworker", "coworker", finance);
        var manager = DemoPerson(ManagerId, "Demo Manager", "manager", finance);

        finance.Admins.Add(admin);
        operations.Admins.Add(admin);

        var position = new Position
        {
            Department = finance,
            Manager = manager,
            Abbreviation = "CFO",
            PositionName = "Chief Financial Officer"
        };

        var users = UserIds
            .Select((id, i) => DemoPerson(id, $"Demo User {i + 1:D2}", $"user{i + 1:D2}", i % 2 == 0 ? finance : operations))
            .ToArray();
        var (user01, user02, user03, user04, user05) = (users[0], users[1], users[2], users[3], users[4]);
        var (user06, user09, user10) = (users[5], users[8], users[9]);

        finance.Admins.Add(user03);
        operations.Admins.Add(user04);
        finance.Admins.Add(user05);
        operations.Admins.Add(user05);

        var user06Position = new Position
        {
            Department = finance,
            Manager = user06,
            Abbreviation = "DCFO",
            PositionName = "Deputy Chief Financial Officer"
        };

        var categories = new[]
        {
            new Category { Department = finance, Name = "Budgeting" },
            new Category { Department = finance, Name = "Procurement" },
            new Category { Department = operations, Name = "Facilities" }
        };

        var sections = new[]
        {
            new Section { Department = finance, Name = "Accounting" },
            new Section { Department = finance, Name = "Treasury" },
            new Section { Department = operations, Name = "Service Desk" }
        };

        var tags = new[]
        {
            new Tag { Name = "Audit" },
            new Tag { Name = "Quarterly" },
            new Tag { Name = "Compliance" }
        };

        var assignments = new List<Assignment>
        {
            NewAssignment(admin, finance, "/1/", 0, $"{finance.Code} {yy} 001", "Annual budget plan",
                year, State.Ongoing, 40,
                category: categories[0], section: sections[0], manager: position,
                solver: solver, coworkerPerson: coworker, tags: [tags[1]]),

            NewAssignment(admin, finance, "/2/", 0, $"{finance.Code} {yy} 002", "Review supplier contracts",
                year, State.Completed, 100,
                category: categories[1], section: sections[1], solver: solver),

            NewAssignment(admin, finance, "/3/", 0, $"{finance.Code} {yy} 003", "Prepare next year's forecast",
                year, State.Ongoing, 10, solver: coworker, tags: [tags[2]],
                due: new DateTime(year, 3, 15)),

            NewAssignment(admin, finance, "/4/", 0, $"{finance.Code} {yy} 004", "Cancelled winter offsite",
                year, State.Canceled, 0, category: categories[0]),

            NewAssignment(member, operations, "/5/", 0, $"{operations.Code} {yy} 001", "Office move checklist",
                year, State.Ongoing, 60,
                category: categories[2], section: sections[2], solver: member)
        };

        assignments.Add(NewAssignment(admin, finance, "/1/1/", 1, $"{finance.Code} {yy} 001 001", "Collect department estimates",
            year, State.Ongoing, 70, parent: assignments[0], solver: solver));
        assignments.Add(NewAssignment(admin, finance, "/1/2/", 1, $"{finance.Code} {yy} 001 002", "Payroll system training",
            year, State.Completed, 100, parent: assignments[0], coworkerPerson: coworker));

        assignments[0].AddParticipant(admin.GUID, Relationship.Coworker, admin);
        assignments[1].AddParticipant(admin.GUID, Relationship.Informed, admin);
        assignments[2].AddParticipant(admin.GUID, Relationship.Solver, admin);

        assignments[1].AddParticipant(user09.GUID, Relationship.Coworker, user09);
        assignments[4].AddParticipant(user10.GUID, Relationship.Coworker, user10);

        Bogus.Randomizer.Seed = new Random(4242);
        var faker = new Bogus.Faker("en");

        var randomPeople = Enumerable.Range(0, RandomPeopleCount)
            .Select(i =>
            {
                var first = faker.Name.FirstName();
                var last = faker.Name.LastName();
                var username = $"{first}.{last}".ToLowerInvariant();
                return new Person
                {
                    GUID = faker.Random.Guid(),
                    DisplayName = $"{first} {last}",
                    Username = username,
                    Email = $"{username}@example.com",
                    Department = i % 2 == 0 ? finance : operations,
                };
            })
            .ToList();

        Person[] fixedPeople = [admin, member, solver, coworker, manager, .. users];
        var peopleByDepartment = fixedPeople.Concat(randomPeople)
            .GroupBy(p => p.Department!.Code)
            .ToDictionary(g => g.Key, g => g.ToList());

        var titleVerbs = new[] { "Review", "Update", "Plan", "Prepare", "Approve", "Assess", "Audit", "Renew", "Document", "Check" };
        var titleNouns = new[] { "budget", "vendor list", "inventory", "staffing plan", "policy", "equipment", "forecast", "security checklist", "contracts", "supplies" };
        var randomStates = new[] { State.Ongoing, State.Completed, State.Canceled };

        var nextPath = 100;
        var nextCode = new Dictionary<int, int> { [finance.Code] = 100, [operations.Code] = 100 };
        var randomComments = new List<Comment>();

        const int randomAssignmentCount = 180;
        for (var i = 0; i < randomAssignmentCount; i++)
        {
            var department = faker.PickRandom(finance, operations);
            var departmentPeople = peopleByDepartment[department.Code];
            var author = faker.PickRandom(departmentPeople);

            var state = faker.PickRandom(randomStates);
            var percent = state switch
            {
                State.Completed => 100,
                State.Canceled => 0,
                _ => faker.Random.Int(0, 90)
            };

            var code = $"{department.Code} {yy} {nextCode[department.Code]++:D3}";
            var path = $"/{nextPath++}/";
            var name = $"{faker.PickRandom(titleVerbs)} {faker.PickRandom(titleNouns)}";

            var category = faker.Random.Bool(0.6f) ? Array.Find(categories, c => c.Department == department) : null;
            var section = faker.Random.Bool(0.5f) ? Array.Find(sections, c => c.Department == department) : null;

            var sv = faker.Random.Bool(0.7f) ? faker.PickRandom(departmentPeople) : null;
            if (sv == author)
                sv = null;
            var cw = faker.Random.Bool(0.5f) ? faker.PickRandom(departmentPeople) : null;
            if (cw == author || cw == sv)
                cw = null;

            var tagPick = faker.Random.Bool(0.4f) ? new[] { faker.PickRandom(tags) } : null;
            var due = new DateTime(year, faker.Random.Int(1, 12), faker.Random.Int(1, 28));

            var a = NewAssignment(author, department, path, 0, code, name,
                year, state, percent,
                category: category, section: section, solver: sv, coworkerPerson: cw, tags: tagPick, due: due);
            assignments.Add(a);

            var commentCount = faker.Random.Int(0, 3);
            for (var c = 0; c < commentCount; c++)
            {
                randomComments.Add(new Comment
                {
                    Assignment = a,
                    Author = faker.PickRandom(departmentPeople),
                    DateCreated = new DateTime(year, faker.Random.Int(1, 12), faker.Random.Int(1, 28), faker.Random.Int(6, 18), faker.Random.Int(0, 59), 0),
                    Text = faker.Lorem.Sentence(faker.Random.Int(6, 14))
                });
            }
        }

        var comments = new[]
        {
            new Comment
            {
                Assignment = assignments[0],
                Author = solver,
                DateCreated = new DateTime(year, 2, 3, 9, 15, 0),
                Text = "The February estimates are in, waiting for Operations to confirm theirs."
            },
            new Comment
            {
                Assignment = assignments[0],
                Author = admin,
                DateCreated = new DateTime(year, 2, 4, 14, 40, 0),
                Text = "Thanks. Please line up the training date with HR."
            },
            new Comment
            {
                Assignment = assignments[2],
                Author = coworker,
                DateCreated = new DateTime(year, 3, 20, 8, 5, 0),
                Text = "Some departments still haven't sent their numbers, chasing them."
            }
        };

        context.Departments.AddRange(finance, operations);
        context.People.AddRange(fixedPeople);
        context.People.AddRange(randomPeople);
        context.Comments.AddRange(comments);
        context.Comments.AddRange(randomComments);
        context.Positions.AddRange(position, user06Position);
        context.Categories.AddRange(categories);
        context.Sections.AddRange(sections);
        context.Tags.AddRange(tags);
        context.Assignments.AddRange(assignments);

        await context.SaveChangesAsync(ct);

        logger.LogInformation(
            "Demo seed completed: {Departments} departments, {People} people ({Fixed} fixed + {Random} random), {Assignments} assignments, {Comments} comments.",
            2, fixedPeople.Length + randomPeople.Count, fixedPeople.Length, randomPeople.Count,
            assignments.Count, comments.Length + randomComments.Count);
    }

    private static Assignment NewAssignment(
        Person createdBy,
        Department department,
        string hierarchyPath,
        int level,
        string code,
        string name,
        int year,
        State state,
        int percentFinished,
        Assignment? parent = null,
        Category? category = null,
        Section? section = null,
        Position? manager = null,
        Person? solver = null,
        Person? coworkerPerson = null,
        Tag[]? tags = null,
        DateTime? due = null)
    {
        var started = new DateTime(year, 1, 10);
        due ??= new DateTime(year, 11, 30);

        var assignment = Assignment.Create(
            createdByGuid: createdBy.GUID,
            name: name,
            description: $"Demo assignment \"{name}\" created by the local seed.",
            year: year,
            level: level,
            parentId: null,
            categoryId: null,
            dateStarted: started,
            dateOfExpectedCompletion: due.Value,
            percentFinished: percentFinished,
            dateCreated: started.AddDays(-5));

        assignment.CreatedBy = createdBy;
        assignment.Parent = parent;
        assignment.Category = category;
        assignment.AssignHierarchyPath(HierarchyId.Parse(hierarchyPath));
        assignment.AssignCode(code);
        assignment.ChangeState(state, state == State.Ongoing ? null : new DateTime(year, 6, 15));

        assignment.AddDepartment(department.Id, department);

        assignment.PrimaryDepartment = department;

        if (section is not null)
            assignment.AddSection(section);
        if (tags is not null)
            assignment.SetTags(tags);

        if (solver is not null)
            assignment.AddParticipant(solver.GUID, Relationship.Solver, solver);

        if (coworkerPerson is not null)
            assignment.AddParticipant(coworkerPerson.GUID, Relationship.Coworker, coworkerPerson);

        return assignment;
    }

    private static Person DemoPerson(Guid id, string displayName, string username, Department department) => new()
    {
        GUID = id,
        DisplayName = displayName,
        Username = username,
        Email = $"{username}@example.com",
        Department = department,
    };
}
