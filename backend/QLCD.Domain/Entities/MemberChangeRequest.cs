using QLCD.Domain.Common;
using QLCD.Domain.Enums;

namespace QLCD.Domain.Entities;

public enum MemberChangeKind { InternalTransfer = 1, Suspend = 2, Restore = 3, TransferOut = 4 }
public enum MemberChangeState { Draft = 1, PendingApproval = 2, PendingReception = 3, Completed = 4, Returned = 5, Rejected = 6, ReceptionRejected = 7, Cancelled = 8 }

// Union is the only enabled adapter. No implicit conversion to another organization's membership.
public class MemberChangeRequest : BaseEntity
{
    public Guid MemberId { get; set; }
    public string OrganizationKind { get; set; } = "Union";
    public Guid SourceUnitId { get; set; }
    public Guid? DestinationUnitId { get; set; }
    public MemberChangeKind Kind { get; set; }
    public MemberChangeState State { get; set; } = MemberChangeState.Draft;
    public bool IsOpen { get; set; } = true;
    public required string Reason { get; set; }
    public string? Description { get; set; }
    public DateTime? ProposedDate { get; set; }
    public string? Note { get; set; }
    public DateTime? EffectiveAtUtc { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public Guid? ReceivedByAccountId { get; set; }
    public Guid? EvidenceFileId { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public Guid? SubmittedByAccountId { get; set; }
    public Guid? ApprovedByAccountId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class MemberChangeEvent : BaseEntity
{
    public Guid RequestId { get; set; }
    public Guid ActorAccountId { get; set; }
    public required string Action { get; set; }
    public string? Comment { get; set; }
    public MemberChangeState State { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

public class MembershipPeriod : BaseEntity
{
    public Guid MemberId { get; set; }
    public Guid UnitId { get; set; }
    // null is explicitly unknown legacy history, never an invented joining date.
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public Guid RequestId { get; set; }
}

public class MemberOfficeHistory : BaseEntity
{
    public Guid MemberId { get; set; }
    public Guid UnitId { get; set; }
    public VaiTroCongDoan Office { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime EndedAtUtc { get; set; }
    public Guid RequestId { get; set; }
}

public class MemberChangeNotification : BaseEntity
{
    public Guid RequestId { get; set; }
    public Guid RecipientAccountId { get; set; }
    public required string Event { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
