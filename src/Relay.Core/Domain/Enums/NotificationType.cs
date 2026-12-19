namespace Relay.Core.Domain.Enums;

public enum NotificationType
{
    AssignmentCreated,
    CommentAdded,
    AttachmentAdded,
    AssignmentEdited,
    PersonAdded,
    PersonRemoved,
    AssignmentCompleted,
    AssignmentDue,
    AssignmentInReview,
    AssignmentShared,
    AssignmentUnshared,
    // only append.
    Mentioned,
    // their own bell kinds instead of AssignmentEdited.
    ReviewRejected,
    AncestorCanceled,
    AncestorReopened,
    // the one reminder after the deadline.
    AssignmentOverdue
}
