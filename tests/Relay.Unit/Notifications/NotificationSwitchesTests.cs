using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Api.Controllers;
using Relay.Core.Contracts.Notifications;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Mentions;
using Relay.Infra.Notifications;

namespace Relay.Unit.Notifications;

/// <summary>
/// "Mention notifications": the app-wide switch is the super-admin's and survives
/// a restart; each user's switch shows only while it is on, and is on for someone who never touched it.
/// </summary>
public sealed class NotificationSwitchesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tt-switches-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private string File => Path.Combine(_dir, "notification-switches.json");

    [Fact]
    public void The_app_wide_switch_is_on_until_turned_off_and_stays_off_after_a_restart()
    {
        var store = new NotificationSwitchesStore(File, NullLogger<NotificationSwitchesStore>.Instance);
        store.MentionNotices.ShouldBeTrue();

        store.SetMentionNotices(false);

        new NotificationSwitchesStore(File, NullLogger<NotificationSwitchesStore>.Instance).MentionNotices.ShouldBeFalse();
    }

    private static NotificationSwitchesV1Controller Controller(INotificationSwitchesStore store, bool superAdmin)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        return new NotificationSwitchesV1Controller(store, Substitute.For<IMentionPreferences>(), NullLoggerFactory.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) },
            },
        };
    }

    [Fact]
    public void Only_a_super_admin_reads_or_changes_the_app_wide_switch()
    {
        var store = Substitute.For<INotificationSwitchesStore>();

        Controller(store, superAdmin: false).Get().Result.ShouldBeOfType<ForbidResult>();
        Controller(store, superAdmin: false).Set(new(false)).Result.ShouldBeOfType<ForbidResult>();
        store.DidNotReceive().SetMentionNotices(Arg.Any<bool>());

        Controller(store, superAdmin: true).Set(new(false)).Result.ShouldBeOfType<OkObjectResult>();
        store.Received().SetMentionNotices(false);
    }

    [Fact]
    public async Task A_user_who_never_touched_it_has_it_on_and_it_is_hidden_while_the_app_wide_one_is_off()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var switches = Substitute.For<INotificationSwitchesStore>();
        var me = Guid.NewGuid();

        switches.MentionNotices.Returns(true);
        (await new MentionPreferences(uow, switches).GetAsync(me)).ShouldBe(new MentionPreferencesResponse(true, true));

        switches.MentionNotices.Returns(false);
        (await new MentionPreferences(uow, switches).GetAsync(me)).Available.ShouldBeFalse();
    }

    [Fact]
    public async Task Turning_it_off_is_stored_on_the_person()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var me = Guid.NewGuid();
        var person = new Person { GUID = me };
        uow.PeopleRepository.GetByGuidAsync(me).Returns(person);

        var response = await new MentionPreferences(uow, Substitute.For<INotificationSwitchesStore>()).SetAsync(me, false);

        response.MentionNotices.ShouldBeFalse();
        person.MentionNoticesOff.ShouldBeTrue();
        await uow.PeopleRepository.Received().UpdateAsync(person);
    }
}
