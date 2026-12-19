using Relay.Core.Contracts.Notifications;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Mentions;

/// <summary>
/// The Profile switch "Mention notifications". <see cref="Available"/> is false
/// while the super-admin switch is off: the page then hides it.
/// </summary>
public sealed record MentionPreferencesResponse(bool Available, bool MentionNotices);

public interface IMentionPreferences
{
    Task<MentionPreferencesResponse> GetAsync(Guid user);

    Task<MentionPreferencesResponse> SetAsync(Guid user, bool mentionNotices);
}

public sealed class MentionPreferences(IUnitOfWork unitOfWork, INotificationSwitchesStore switches) : IMentionPreferences
{
    public async Task<MentionPreferencesResponse> GetAsync(Guid user)
    {
        var person = await unitOfWork.PeopleRepository.FindByGuidAsync(user);
        return new MentionPreferencesResponse(switches.MentionNotices, person is null || !person.MentionNoticesOff);
    }

    public async Task<MentionPreferencesResponse> SetAsync(Guid user, bool mentionNotices)
    {
        await unitOfWork.PeopleRepository.TryCreateAsync(user.ToString());
        var person = await unitOfWork.PeopleRepository.GetByGuidAsync(user);
        person.MentionNoticesOff = !mentionNotices;
        await unitOfWork.PeopleRepository.UpdateAsync(person);
        return new MentionPreferencesResponse(switches.MentionNotices, mentionNotices);
    }
}
