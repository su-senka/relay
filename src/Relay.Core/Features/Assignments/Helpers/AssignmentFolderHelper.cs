namespace Relay.Core.Features.Assignments.Helpers;

public static class AssignmentFolderHelper
{
    public static string ToStorageFolder(Guid publicId) => publicId.ToString();

    public static string GetRootCode(string assignmentCode)
    {
        if (string.IsNullOrWhiteSpace(assignmentCode) || assignmentCode.Length < 5)
            throw new ArgumentException("Assignment code must be at least 5 characters.", nameof(assignmentCode));

        return assignmentCode.Substring(0, 5);
    }
}
