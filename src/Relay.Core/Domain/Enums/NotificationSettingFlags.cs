namespace Relay.Core.Domain.Enums;

[Flags]
public enum NotificationSettingFlags
{
    None = 0,
    OnTaskChange = 1,
    NewAttachments = 2,
    OnComments = 4,
    All = 7
}
