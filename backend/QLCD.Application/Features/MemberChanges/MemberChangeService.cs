using System.ComponentModel.DataAnnotations;
using System.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QLCD.Application.Common;
using QLCD.Application.Common.Interfaces;
using QLCD.Domain.Entities;
using QLCD.Domain.Enums;
using QLCD.Domain.Security;

namespace QLCD.Application.Features.MemberChanges;

public sealed class MemberChangeConflictException(string message) : ArgumentException(message);
public enum MemberChangeAction { Create, Edit, Submit, Approve, Reject, Return, Receive, RejectReception, Cancel, CreateAndSubmit }
public record MemberChangeCommand : IRequest<Guid>
{
    [System.Text.Json.Serialization.JsonIgnore] public string? Trace { get; init; }
    public Guid? Id { get; init; }
    public Guid MemberId { get; init; }
    public Guid? DestinationUnitId { get; init; }
    public MemberChangeKind Kind { get; init; }
    [StringLength(500)] public string? Reason { get; init; }
    [StringLength(2000)] public string? Description { get; init; }
    [StringLength(500)] public string? Note { get; init; }
    public DateTime? ProposedDate { get; init; }
    public Guid? EvidenceFileId { get; init; }
    public Guid? Version { get; init; }
    [StringLength(1000)] public string? Comment { get; init; }
    // Set only by the controller/compatibility adapter, never bound from a JSON body.
    [System.Text.Json.Serialization.JsonIgnore] public MemberChangeAction Action { get; init; }
}

public sealed class MemberChangeCommandHandler(MemberChangeService service) : IRequestHandler<MemberChangeCommand, Guid>
{
    public Task<Guid> Handle(MemberChangeCommand command, CancellationToken ct) => service.ExecuteAsync(command, ct);
}

public sealed class MemberChangeService(IQLCDDbContext db, IOrganizationScopeService scope,
    ICurrentUserService user, EvidenceLinks evidence, TimeProvider clock)
{
    private static readonly SemaphoreSlim InMemoryWrites = new(1, 1);
    private Guid Actor => user.UserId is Guid actor && actor != Guid.Empty && SecurityRoles.IsStaff(user.Role)
        ? actor : throw new UnauthorizedAccessException();
    public bool CanApprove => user.Role == SecurityRoles.Central;

    public async Task<Guid> ExecuteAsync(MemberChangeCommand cmd, CancellationToken ct)
    {
        _ = Actor;
        IDbContextTransaction? transaction = null;
        var relational = db.Database.IsRelational();
        if (!relational) await InMemoryWrites.WaitAsync(ct);
        try
        {
            var memberId = cmd.Id is Guid requestId
                ? await db.MemberChangeRequests.AsNoTracking().Where(r => r.Id == requestId).Select(r => r.MemberId).SingleOrDefaultAsync(ct)
                : cmd.MemberId;
            if (memberId == Guid.Empty) throw new KeyNotFoundException();
            if (relational) transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            // Transaction-owned per-member lock serializes submit/receive without a global write bottleneck.
            if (db.Database.ProviderName?.Contains("SqlServer") == true)
            {
                var resource = "QLCD.MemberChange." + memberId.ToString("N");
                await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r < 0 THROW 51001, 'Member change is busy.', 1;", ct);
            }
            MemberChangeRequest request;
            var creating = cmd.Action is MemberChangeAction.Create or MemberChangeAction.CreateAndSubmit;
            if (creating)
            {
                var member = await db.DoanViens.SingleOrDefaultAsync(m => m.Id == memberId, ct) ?? throw new KeyNotFoundException();
                await RequireSource(member.MaToCongDoan, ct);
                request = new MemberChangeRequest { MemberId = member.Id, SourceUnitId = member.MaToCongDoan,
                    CreatedByAccountId = Actor, Reason = "" };
                ApplyDraft(request, cmd);
                await CheckConditions(request, member, ct);
                if (await db.MemberChangeRequests.AnyAsync(r => r.MemberId == member.Id && r.IsOpen, ct))
                    throw new MemberChangeConflictException("Thành viên đã có yêu cầu biến động đang xử lý.");
                db.MemberChangeRequests.Add(request);
                await LinkEvidence(request, ct);
                AddEvent(request, "Create", null);
                if (cmd.Action == MemberChangeAction.CreateAndSubmit) await Submit(request, ct);
            }
            else
            {
                request = await db.MemberChangeRequests.SingleOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new KeyNotFoundException();
                await RequireVisible(request, ct);
                // A repeated reception by an authorized destination is a no-op, including stale versions.
                if (cmd.Action == MemberChangeAction.Receive && request.State == MemberChangeState.Completed)
                {
                    await RequireReceiver(request, ct);
                    if (request.ReceivedByAccountId is null) throw new MemberChangeConflictException("Yêu cầu này không có bước tiếp nhận để lặp lại.");
                    return request.Id;
                }
                if (cmd.Version != request.Version) throw new MemberChangeConflictException("Yêu cầu đã thay đổi. Hãy tải lại trước khi xử lý.");
                if (cmd.Action == MemberChangeAction.Edit)
                {
                    await RequireSource(request.SourceUnitId, ct);
                    RequireState(request, MemberChangeState.Draft, MemberChangeState.Returned);
                    ApplyDraft(request, cmd);
                    var member = await db.DoanViens.SingleAsync(m => m.Id == request.MemberId, ct);
                    await CheckConditions(request, member, ct);
                    await LinkEvidence(request, ct);
                    AddEvent(request, "Edit", null);
                }
                else if (cmd.Action == MemberChangeAction.Submit) await Submit(request, ct);
                else if (cmd.Action is MemberChangeAction.Approve or MemberChangeAction.Reject or MemberChangeAction.Return)
                {
                    if (!CanApprove || !await scope.IsInScopeAsync(request.SourceUnitId, ct)) throw new UnauthorizedAccessException();
                    RequireState(request, MemberChangeState.PendingApproval);
                    if (cmd.Action != MemberChangeAction.Approve) RequireComment(cmd.Comment);
                    if (cmd.Action == MemberChangeAction.Approve)
                    {
                        var member = await db.DoanViens.SingleOrDefaultAsync(m => m.Id == request.MemberId, ct) ?? throw new MemberChangeConflictException("Hồ sơ không còn hiệu lực.");
                        await CheckConditions(request, member, ct);
                        request.ApprovedByAccountId = Actor; request.ApprovedAtUtc = clock.GetUtcNow().UtcDateTime;
                        if (NeedsReception(request)) request.State = MemberChangeState.PendingReception;
                        else await Complete(request, member, ct);
                    }
                    else request.State = cmd.Action == MemberChangeAction.Return ? MemberChangeState.Returned : MemberChangeState.Rejected;
                    AddEvent(request, cmd.Action.ToString(), cmd.Comment);
                    await Notify(request, ct);
                }
                else if (cmd.Action is MemberChangeAction.Receive or MemberChangeAction.RejectReception)
                {
                    RequireState(request, MemberChangeState.PendingReception);
                    await RequireReceiver(request, ct);
                    if (cmd.Action == MemberChangeAction.RejectReception)
                    {
                        RequireComment(cmd.Comment);
                        request.State = MemberChangeState.ReceptionRejected;
                    }
                    else
                    {
                        var member = await db.DoanViens.SingleOrDefaultAsync(m => m.Id == request.MemberId, ct) ?? throw new MemberChangeConflictException("Hồ sơ không còn hiệu lực.");
                        await CheckConditions(request, member, ct);
                        request.ReceivedByAccountId = Actor; request.ReceivedAtUtc = clock.GetUtcNow().UtcDateTime;
                        await Complete(request, member, ct);
                    }
                    AddEvent(request, cmd.Action.ToString(), cmd.Comment);
                    await Notify(request, ct);
                }
                else if (cmd.Action == MemberChangeAction.Cancel)
                {
                    RequireState(request, MemberChangeState.Draft, MemberChangeState.Returned, MemberChangeState.PendingApproval, MemberChangeState.PendingReception);
                    await RequireSource(request.SourceUnitId, ct);
                    // After approval only the approving authority can revoke it.
                    if (request.State == MemberChangeState.PendingReception && !CanApprove) throw new UnauthorizedAccessException();
                    RequireComment(cmd.Comment);
                    request.State = MemberChangeState.Cancelled;
                    AddEvent(request, "Cancel", cmd.Comment);
                    await Notify(request, ct);
                }
                else throw new ArgumentException("Thao tác không hợp lệ.");
            }
            request.IsOpen = request.State is MemberChangeState.Draft or MemberChangeState.Returned or MemberChangeState.PendingApproval or MemberChangeState.PendingReception;
            request.Version = Guid.NewGuid();
            request.UpdatedDate = clock.GetUtcNow().UtcDateTime; request.UpdatedAtUtc = request.UpdatedDate.Value;
            db.AuditLogs.Add(new AuditLog { EntityName = nameof(MemberChangeRequest), RecordId = request.Id,
                Action = "MEMBER_CHANGE", UserId = Actor.ToString(), CorrelationId = cmd.Trace, NewValues = request.State.ToString() });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return request.Id;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
            if (!relational) InMemoryWrites.Release();
        }
    }

    private void ApplyDraft(MemberChangeRequest r, MemberChangeCommand cmd)
    {
        if (!Enum.IsDefined(cmd.Kind) || string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Length > 500
            || cmd.Description?.Length > 2000 || cmd.Note?.Length > 500) throw new ArgumentException("Thông tin yêu cầu chưa hợp lệ.");
        r.Kind = cmd.Kind; r.Reason = cmd.Reason.Trim(); r.Description = cmd.Description;
        r.Note = cmd.Note; r.ProposedDate = cmd.ProposedDate?.Date; r.DestinationUnitId = cmd.DestinationUnitId;
        // Submitted evidence is immutable, so replacing it after return would orphan a linked file.
        if (r.EvidenceFileId.HasValue && cmd.EvidenceFileId != r.EvidenceFileId)
            throw new ArgumentException("Giữ tệp đã gắn; nếu cần thay minh chứng, hủy và lập yêu cầu mới.");
        r.EvidenceFileId = cmd.EvidenceFileId;
    }
    private async Task Submit(MemberChangeRequest r, CancellationToken ct)
    {
        await RequireSource(r.SourceUnitId, ct);
        RequireState(r, MemberChangeState.Draft, MemberChangeState.Returned);
        var member = await db.DoanViens.SingleOrDefaultAsync(m => m.Id == r.MemberId, ct) ?? throw new KeyNotFoundException();
        await CheckConditions(r, member, ct);
        await LinkEvidence(r, ct);
        r.State = MemberChangeState.PendingApproval; r.SubmittedByAccountId = Actor; r.SubmittedAtUtc = clock.GetUtcNow().UtcDateTime;
        AddEvent(r, "Submit", null); await Notify(r, ct);
    }
    private async Task LinkEvidence(MemberChangeRequest r, CancellationToken ct)
    {
        if (r.EvidenceFileId is Guid fileId)
        {
            var file = await db.EvidenceFiles.SingleOrDefaultAsync(f => f.Id == fileId, ct) ?? throw new KeyNotFoundException();
            if (file.ModuleName is not ("MemberChanges" or "Members")) throw new ArgumentException("Minh chứng không thuộc phân hệ biến động.");
            await evidence.AttachAsync(fileId.ToString(), file.ModuleName, r.Id, r.SourceUnitId, ct);
        }
    }
    private async Task CheckConditions(MemberChangeRequest r, DoanVien member, CancellationToken ct)
    {
        if (member.MaToCongDoan != r.SourceUnitId) throw new MemberChangeConflictException("Đơn vị hiện tại đã thay đổi.");
        if (!await db.DonViCongDoans.OperationalUnits().AnyAsync(u => u.Id == r.SourceUnitId, ct)) throw new MemberChangeConflictException("Đơn vị nguồn không hoạt động.");
        var active = member.TrangThai is TrangThaiDoanVien.DangSinhHoat or TrangThaiDoanVien.KhoiPhuc;
        if (r.Kind == MemberChangeKind.Restore ? member.TrangThai != TrangThaiDoanVien.TamDung : !active)
            throw new MemberChangeConflictException("Trạng thái thành viên không phù hợp loại biến động.");
        if (r.Kind is MemberChangeKind.InternalTransfer or MemberChangeKind.Restore)
        {
            if (r.DestinationUnitId is not Guid destination || (r.Kind == MemberChangeKind.InternalTransfer && destination == r.SourceUnitId))
                throw new ArgumentException("Đơn vị đích không hợp lệ.");
            if (r.Kind == MemberChangeKind.Restore && destination == r.SourceUnitId) return;
            if (!await db.DonViCongDoans.EligibleUnits().AnyAsync(u => u.Id == destination, ct))
                throw new MemberChangeConflictException("Đích phải là tổ hoạt động hoặc CĐBP hoạt động chưa có tổ.");
        }
        else if (r.DestinationUnitId.HasValue) throw new ArgumentException("Loại biến động này không có đơn vị đích nội bộ.");
    }
    private async Task Complete(MemberChangeRequest r, DoanVien member, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (r.ProposedDate?.Date > now.Date) throw new MemberChangeConflictException("Chưa đến ngày dự kiến; không cập nhật quân số trước ngày này.");
        var open = await db.MembershipPeriods.SingleOrDefaultAsync(p => p.MemberId == member.Id && p.EndedAtUtc == null, ct);
        if (r.Kind != MemberChangeKind.Restore)
        {
            if (open is null) db.MembershipPeriods.Add(new MembershipPeriod { MemberId = member.Id, UnitId = r.SourceUnitId, StartedAtUtc = null, EndedAtUtc = now, RequestId = r.Id });
            else open.EndedAtUtc = now;
        }
        else if (open is not null) throw new MemberChangeConflictException("Giai đoạn sinh hoạt chưa kết thúc.");
        if (r.Kind is MemberChangeKind.InternalTransfer or MemberChangeKind.Restore)
        {
            member.MaToCongDoan = r.DestinationUnitId!.Value;
            member.TrangThai = TrangThaiDoanVien.DangSinhHoat;
            db.MembershipPeriods.Add(new MembershipPeriod { MemberId = member.Id, UnitId = member.MaToCongDoan, StartedAtUtc = now, RequestId = r.Id });
        }
        else member.TrangThai = r.Kind == MemberChangeKind.Suspend ? TrangThaiDoanVien.TamDung : TrangThaiDoanVien.ChuyenDi;
        if (member.VaiTro != VaiTroCongDoan.DoanVien)
        {
            db.MemberOfficeHistorys.Add(new MemberOfficeHistory { MemberId = member.Id, UnitId = r.SourceUnitId, Office = member.VaiTro, EndedAtUtc = now, RequestId = r.Id });
            member.VaiTro = VaiTroCongDoan.DoanVien;
        }
        db.LichSuBienDongs.Add(new LichSuBienDong { DoanVienId = member.Id, TuToCongDoanId = r.SourceUnitId,
            DenToCongDoanId = r.DestinationUnitId, LyDo = r.Reason, NguoiThucHienId = Actor, NgayHieuLuc = now,
            LoaiBienDong = r.Kind switch { MemberChangeKind.Suspend => LoaiBienDong.TamDungSinhHoat,
                MemberChangeKind.Restore => LoaiBienDong.KhoiPhucSinhHoat, MemberChangeKind.TransferOut => LoaiBienDong.ChuyenSinhHoat, _ => LoaiBienDong.ChuyenSinhHoat } });
        r.State = MemberChangeState.Completed; r.EffectiveAtUtc = now;
    }
    private void AddEvent(MemberChangeRequest r, string action, string? comment) => db.MemberChangeEvents.Add(new MemberChangeEvent {
        RequestId = r.Id, ActorAccountId = Actor, Action = action, Comment = comment, State = r.State, OccurredAtUtc = clock.GetUtcNow().UtcDateTime });
    private async Task Notify(MemberChangeRequest r, CancellationToken ct)
    {
        var includeTarget = r.State is MemberChangeState.PendingReception or MemberChangeState.Completed or MemberChangeState.ReceptionRejected or MemberChangeState.Cancelled;
        var units = await db.DonViCongDoans.Where(u => u.Id == r.SourceUnitId || (includeTarget && u.Id == r.DestinationUnitId)).Select(u => new { u.Id, u.MaParent }).ToListAsync(ct);
        var ids = units.Select(u => u.Id).Concat(units.Where(u => u.MaParent.HasValue).Select(u => u.MaParent!.Value)).ToList();
        var recipients = await db.TaiKhoans.Where(a => a.TrangThai && (a.VaiTro == SecurityRoles.Central
            || (a.OrganizationId != null && ids.Contains(a.OrganizationId.Value)))).Select(a => a.Id).ToListAsync(ct);
        foreach (var actor in recipients.Append(r.CreatedByAccountId).Distinct()) db.MemberChangeNotifications.Add(new MemberChangeNotification {
            RequestId = r.Id, RecipientAccountId = actor, Event = r.State.ToString() + ":" + r.Version.ToString("N")[..8] });
    }
    public async Task RequireVisible(MemberChangeRequest r, CancellationToken ct)
    {
        _ = Actor;
        if (await scope.GetAllowedOrganizationIdsAsync(ct) is null) return;
        var source = await scope.IsInScopeAsync(r.SourceUnitId, ct);
        var target = (r.State is MemberChangeState.PendingReception or MemberChangeState.Completed or MemberChangeState.ReceptionRejected || (r.State == MemberChangeState.Cancelled && r.ApprovedByAccountId != null))
            && r.DestinationUnitId is Guid d && await CanReceiveAt(d, ct);
        if (!source && !target) throw new KeyNotFoundException();
    }
    public Task<bool> CanReceiveAt(Guid destination, CancellationToken ct) => ReceiverScope(destination, ct);
    private async Task<bool> ReceiverScope(Guid destination, CancellationToken ct) =>
        (user.OrganizationId == destination || user.Role == SecurityRoles.Department) && await scope.IsInScopeAsync(destination, ct);
    private async Task RequireReceiver(MemberChangeRequest r, CancellationToken ct)
    {
        if (r.DestinationUnitId is not Guid d || !await CanReceiveAt(d, ct)) throw new UnauthorizedAccessException();
    }
    private async Task RequireSource(Guid source, CancellationToken ct)
    {
        _ = Actor; if (!await scope.IsInScopeAsync(source, ct)) throw new UnauthorizedAccessException();
    }
    private static bool NeedsReception(MemberChangeRequest r) => r.Kind == MemberChangeKind.InternalTransfer || (r.Kind == MemberChangeKind.Restore && r.DestinationUnitId != r.SourceUnitId);
    private static void RequireState(MemberChangeRequest r, params MemberChangeState[] states)
    { if (!states.Contains(r.State)) throw new MemberChangeConflictException("Trạng thái không cho phép thao tác này."); }
    private static void RequireComment(string? text)
    { if (string.IsNullOrWhiteSpace(text) || text.Length > 1000) throw new ArgumentException("Bắt buộc nhập ý kiến xử lý (tối đa 1.000 ký tự)."); }
}
