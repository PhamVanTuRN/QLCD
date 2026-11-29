using MediatR;
using Microsoft.EntityFrameworkCore;
using QLCD.Application.Common;
using QLCD.Application.Common.Interfaces;
using QLCD.Domain.Entities;
using QLCD.Domain.Enums;
using QLCD.Domain.Security;

namespace QLCD.Application.Features.MemberChanges;

public record MemberChangePolicy(int DueDays = 7);

public record MemberChangeQuery(int Page = 1, int PageSize = 50, string? Search = null, MemberChangeState? State = null,
    string View = "all", Guid? MemberId = null, Guid? Id = null, string? Trace = null) : IRequest<object>;
public record MemberChangeDto(Guid Id, Guid MemberId, string MemberName, string MemberCode, string OrganizationKind,
    Guid SourceUnitId, string SourceUnitName, Guid? DestinationUnitId, string? DestinationUnitName,
    MemberChangeKind Kind, MemberChangeState State, string Reason, string? Description, string? Note, DateTime? ProposedDate,
    DateTime? EffectiveAtUtc, Guid Version, Guid? EvidenceFileId, DateTime CreatedDate, Guid CreatedByAccountId,
    Guid? SubmittedByAccountId, Guid? ApprovedByAccountId, Guid? ReceivedByAccountId, string? CreatedByName, string? ApprovedByName, string? ReceivedByName);

public sealed class MemberChangeQueryHandler(IQLCDDbContext db, IOrganizationScopeService scope, ICurrentUserService user,
    MemberChangeService service, TimeProvider clock, MemberChangePolicy? policy = null) : IRequestHandler<MemberChangeQuery, object>
{
    public async Task<IQueryable<MemberChangeRequest>> Visible(CancellationToken ct)
    {
        if (user.UserId is null || !SecurityRoles.IsStaff(user.Role)) throw new UnauthorizedAccessException();
        var allowed = await scope.GetAllowedOrganizationIdsAsync(ct);
        var query = db.MemberChangeRequests.AsNoTracking();
        if (allowed is not null) query = query.Where(r => allowed.Contains(r.SourceUnitId)
            || (r.DestinationUnitId != null && allowed.Contains(r.DestinationUnitId.Value)
                && (r.State == MemberChangeState.PendingReception || r.State == MemberChangeState.Completed || r.State == MemberChangeState.ReceptionRejected || (r.State == MemberChangeState.Cancelled && r.ApprovedByAccountId != null))));
        return query;
    }
    public async Task<object> Handle(MemberChangeQuery q, CancellationToken ct)
    {
        var offset = PageBounds.Offset(q.Page, q.PageSize); var search = PageBounds.Search(q.Search);
        if (q.State.HasValue && !Enum.IsDefined(q.State.Value)) throw new ArgumentException();
        var query = await Visible(ct);
        if (q.Id is Guid id)
        {
            var entity = await query.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new KeyNotFoundException();
            await service.RequireVisible(entity, ct);
            var item = (await Project(query.Where(r => r.Id == id)).ToListAsync(ct)).Single();
            var timeline = await db.MemberChangeEvents.AsNoTracking().Where(e => e.RequestId == id)
                .OrderBy(e => e.OccurredAtUtc).ThenBy(e => e.Id)
                .Select(e => new { e.Id, e.Action, e.State, e.Comment, e.ActorAccountId, actorName = db.TaiKhoans.IgnoreQueryFilters().Where(a => a.Id == e.ActorAccountId).Select(a => a.HoTen).FirstOrDefault(), e.OccurredAtUtc }).ToListAsync(ct);
            db.AuditLogs.Add(new AuditLog { EntityName = nameof(MemberChangeRequest), RecordId=id, Action="READ_CHANGE", UserId=user.UserId.ToString(), CorrelationId=q.Trace });
            await db.SaveChangesAsync(ct);
            return new { item, timeline, actions = await Actions(entity, ct) };
        }
        var counts = await query.GroupBy(r => r.State).Select(g => new { state = g.Key, count = g.Count() }).ToListAsync(ct);
        if (q.MemberId.HasValue) query = query.Where(r => r.MemberId == q.MemberId);
        if (q.State.HasValue) query = query.Where(r => r.State == q.State);
        var cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-(policy?.DueDays ?? 7));
        query = q.View switch {
            "sent" => query.Where(r => r.CreatedByAccountId == user.UserId),
            "approval" => service.CanApprove ? query.Where(r => r.State == MemberChangeState.PendingApproval) : query.Where(_ => false),
            "reception" => query.Where(r => r.State == MemberChangeState.PendingReception && r.DestinationUnitId != null),
            "overdue" => query.Where(r => (r.State == MemberChangeState.PendingApproval || r.State == MemberChangeState.PendingReception) && (r.UpdatedDate ?? r.CreatedDate) < cutoff),
            "all" => query, _ => throw new ArgumentException("Bộ lọc không hợp lệ.") };
        if (q.View == "reception") {
            var allowed = await scope.GetAllowedOrganizationIdsAsync(ct);
            if (user.Role == SecurityRoles.Department && allowed is not null) query = query.Where(r => allowed.Contains(r.DestinationUnitId!.Value));
            else query = query.Where(r => r.DestinationUnitId == user.OrganizationId);
        }
        if (search is not null) query = query.Where(r => db.DoanViens.Any(m => m.Id == r.MemberId && (m.HoTen.ToLower().Contains(search) || (m.MaNhanVien != null && m.MaNhanVien.ToLower().Contains(search)))) || r.Reason.ToLower().Contains(search));
        var totalCount = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(r => r.CreatedDate).ThenBy(r => r.Id).Skip(offset).Take(q.PageSize)).ToListAsync(ct);
        return new { items, totalCount, page = q.Page, pageSize = q.PageSize, counts };
    }
    private IQueryable<MemberChangeDto> Project(IQueryable<MemberChangeRequest> query) => query.Select(r => new MemberChangeDto(
        r.Id, r.MemberId, db.DoanViens.IgnoreQueryFilters().Where(m => m.Id == r.MemberId).Select(m => m.HoTen).FirstOrDefault() ?? "Hồ sơ lưu trữ",
        db.DoanViens.IgnoreQueryFilters().Where(m => m.Id == r.MemberId).Select(m => m.MaNhanVien).FirstOrDefault() ?? "",
        r.OrganizationKind, r.SourceUnitId, db.DonViCongDoans.IgnoreQueryFilters().Where(u => u.Id == r.SourceUnitId).Select(u => u.TenDonVi).FirstOrDefault() ?? "",
        r.DestinationUnitId, db.DonViCongDoans.IgnoreQueryFilters().Where(u => u.Id == r.DestinationUnitId).Select(u => u.TenDonVi).FirstOrDefault(),
        r.Kind, r.State, r.Reason, r.Description, r.Note, r.ProposedDate, r.EffectiveAtUtc, r.Version, r.EvidenceFileId, r.CreatedDate,
        r.CreatedByAccountId, r.SubmittedByAccountId, r.ApprovedByAccountId, r.ReceivedByAccountId,
        db.TaiKhoans.IgnoreQueryFilters().Where(a => a.Id == r.CreatedByAccountId).Select(a => a.HoTen).FirstOrDefault(),
        db.TaiKhoans.IgnoreQueryFilters().Where(a => a.Id == r.ApprovedByAccountId).Select(a => a.HoTen).FirstOrDefault(),
        db.TaiKhoans.IgnoreQueryFilters().Where(a => a.Id == r.ReceivedByAccountId).Select(a => a.HoTen).FirstOrDefault()));
    private async Task<List<string>> Actions(MemberChangeRequest r, CancellationToken ct)
    {
        var actions = new List<string>();
        var source = await scope.IsInScopeAsync(r.SourceUnitId, ct);
        if (source && r.State is MemberChangeState.Draft or MemberChangeState.Returned) actions.AddRange(["Edit", "Submit"]);
        if (source && (r.State is MemberChangeState.Draft or MemberChangeState.Returned or MemberChangeState.PendingApproval
            || (r.State == MemberChangeState.PendingReception && service.CanApprove))) actions.Add("Cancel");
        if (source && service.CanApprove && r.State == MemberChangeState.PendingApproval) actions.AddRange(["Approve", "Reject", "Return"]);
        if (r.State == MemberChangeState.PendingReception && r.DestinationUnitId is Guid d && await service.CanReceiveAt(d, ct)) actions.AddRange(["Receive", "RejectReception"]);
        return actions;
    }
}

public record MemberChangeDestinationsQuery(int Page = 1, string? Search = null) : IRequest<object>;
public sealed class MemberChangeDestinationsHandler(IQLCDDbContext db, ICurrentUserService user) : IRequestHandler<MemberChangeDestinationsQuery, object>
{
    public async Task<object> Handle(MemberChangeDestinationsQuery q, CancellationToken ct)
    {
        if (user.UserId is null || !SecurityRoles.IsStaff(user.Role)) throw new UnauthorizedAccessException();
        var offset = PageBounds.Offset(q.Page, 50); var search = PageBounds.Search(q.Search);
        var units = db.DonViCongDoans.EligibleUnits();
        if (search is not null) units = units.Where(u => u.TenDonVi.ToLower().Contains(search));
        var items = await units.OrderBy(u => u.TenDonVi).ThenBy(u => u.Id).Skip(offset).Take(51)
            .Select(u => new { u.Id, u.TenDonVi }).ToListAsync(ct);
        return new { data = items.Take(50), hasMore = items.Count > 50 };
    }
}

public record MemberNotificationsQuery(int Page = 1) : IRequest<object>;
public sealed class MemberNotificationsHandler(IQLCDDbContext db, ICurrentUserService user, MemberChangeQueryHandler queries) : IRequestHandler<MemberNotificationsQuery, object>
{
    public async Task<object> Handle(MemberNotificationsQuery q, CancellationToken ct)
    {
        var visible = await queries.Visible(ct); var offset = PageBounds.Offset(q.Page, 20);
        var notifications = db.MemberChangeNotifications.AsNoTracking().Where(n => n.RecipientAccountId == user.UserId && visible.Any(r => r.Id == n.RequestId));
        var unreadCount = await notifications.CountAsync(n => n.ReadAtUtc == null, ct);
        var items = await notifications.OrderByDescending(n => n.CreatedDate).ThenBy(n => n.Id).Skip(offset).Take(21)
            .Select(n => new { n.Id, n.RequestId, n.Event, n.CreatedDate, n.ReadAtUtc }).ToListAsync(ct);
        return new { data = items.Take(20), hasMore = items.Count > 20, unreadCount };
    }
}
public record ReadMemberNotificationCommand(Guid Id) : IRequest<bool>;
public sealed class ReadMemberNotificationHandler(IQLCDDbContext db, ICurrentUserService user, TimeProvider clock, MemberChangeQueryHandler queries) : IRequestHandler<ReadMemberNotificationCommand, bool>
{
    public async Task<bool> Handle(ReadMemberNotificationCommand q, CancellationToken ct)
    {
        var visible = await queries.Visible(ct);
        var row = await db.MemberChangeNotifications.SingleOrDefaultAsync(n => n.Id == q.Id && n.RecipientAccountId == user.UserId && visible.Any(r => r.Id == n.RequestId), ct) ?? throw new KeyNotFoundException();
        row.ReadAtUtc ??= clock.GetUtcNow().UtcDateTime; await db.SaveChangesAsync(ct); return true;
    }
}

public record MemberChangeReportQuery(DateTime? AsOf = null) : IRequest<object>;
public sealed class MemberChangeReportHandler(IQLCDDbContext db, IOrganizationScopeService scope, ICurrentUserService user,
    MemberChangeQueryHandler changes, TimeProvider clock) : IRequestHandler<MemberChangeReportQuery, object>
{
    public async Task<object> Handle(MemberChangeReportQuery q, CancellationToken ct)
    {
        if (!SecurityRoles.IsStaff(user.Role) || user.UserId is null) throw new UnauthorizedAccessException();
        var ids = await scope.GetAllowedOrganizationIdsAsync(ct);
        var members = db.DoanViens.AsNoTracking();
        if (ids is not null) members = members.Where(m => ids.Contains(m.MaToCongDoan));
        var requests = await changes.Visible(ct);
        var pendingApproval = await requests.CountAsync(r => r.State == MemberChangeState.PendingApproval, ct);
        var pendingReception = await requests.CountAsync(r => r.State == MemberChangeState.PendingReception, ct);
        var completed = await requests.CountAsync(r => r.State == MemberChangeState.Completed, ct);
        var periods = db.MembershipPeriods.AsNoTracking();
        if (ids is not null) periods = periods.Where(p => ids.Contains(p.UnitId));
        var units = db.DonViCongDoans.AsNoTracking();
        if (ids is not null) units = units.Where(u => ids.Contains(u.Id));
        if (q.AsOf is DateTime at)
        {
            var instant = DateTime.SpecifyKind(at, DateTimeKind.Utc);
            if (instant > clock.GetUtcNow().UtcDateTime) throw new ArgumentException("Không dự báo quân số tương lai.");
            var known = periods.Where(p => p.StartedAtUtc != null && p.StartedAtUtc <= instant && (p.EndedAtUtc == null || p.EndedAtUtc > instant));
            var counts = await known.GroupBy(p => p.UnitId).Select(g => new { unitId = g.Key, active = g.Count() }).ToListAsync(ct);
            var membersWithKnownHistory = await periods.Where(p => p.StartedAtUtc != null).Select(p => p.MemberId).Distinct().CountAsync(ct);
            return new { asOf = instant, counts, incompleteHistory = true,
                note = "Chỉ đếm giai đoạn có thời điểm bắt đầu đã biết; không suy diễn lịch sử từ đơn vị hiện tại.",
                unknownLegacyPeriods = await periods.CountAsync(p => p.StartedAtUtc == null, ct), membersWithKnownHistory };
        }
        var active = members.Where(m => m.TrangThai == TrangThaiDoanVien.DangSinhHoat || m.TrangThai == TrangThaiDoanVien.KhoiPhuc);
        var pendingMembers = requests.Where(r => r.Kind == MemberChangeKind.InternalTransfer && (r.State == MemberChangeState.PendingApproval || r.State == MemberChangeState.PendingReception)).Select(r => r.MemberId);
        return new { organizationKind = "Union", uniquePeople = await members.CountAsync(ct), memberships = await members.CountAsync(ct),
            active = await active.CountAsync(ct), inactive = await members.CountAsync(m => m.TrangThai == TrangThaiDoanVien.TamDung, ct),
            transferredOut = await members.CountAsync(m => m.TrangThai == TrangThaiDoanVien.ChuyenDi, ct),
            pendingTransfer = await active.CountAsync(m => pendingMembers.Contains(m.Id), ct), pendingApproval, pendingReception, completed,
            units = await active.GroupBy(m => m.MaToCongDoan).Select(g => new { unitId = g.Key, active = g.Count() }).ToListAsync(ct),
            note = "Quân số đang chuyển là tập con quân số hiện tại. Chưa có adapter Đoàn Thanh niên/Hội Phụ nữ." };
    }
}

public record MemberPersonalHistoryQuery(Guid MemberId, string Module, int Page = 1, string? Trace = null) : IRequest<object>;
public sealed class MemberHistoricalRecord { public Guid Id {get;init;} public Guid? SourceUnitId {get;init;} public DateTime RecordedAtUtc {get;init;} public string Summary {get;init;} = ""; public decimal? Amount {get;init;} }
public sealed class MemberPersonalHistoryHandler(IQLCDDbContext db, IOrganizationScopeService scope, ICurrentUserService user) : IRequestHandler<MemberPersonalHistoryQuery, object>
{
    public async Task<object> Handle(MemberPersonalHistoryQuery q, CancellationToken ct)
    {
        if (user.Role is not (SecurityRoles.Central or SecurityRoles.Department or SecurityRoles.Team) || user.UserId is null || !await scope.IsMemberInScopeAsync(q.MemberId, ct)) throw new KeyNotFoundException();
        var offset = PageBounds.Offset(q.Page, 50);
        IQueryable<MemberHistoricalRecord> rows = q.Module switch {
            "Finance" => db.TaiChinhCongDoans.Where(r => r.DoanVienId == q.MemberId && (user.Role != SecurityRoles.Team || r.LoaiGiaoDich == "THU_DOAN_PHI")).Select(r => new MemberHistoricalRecord {Id=r.Id,SourceUnitId=r.DonViId,RecordedAtUtc=r.NgayGiaoDich,Summary=r.LoaiGiaoDich,Amount=r.SoTien}),
            "Welfare" => db.PhucLoiDoanViens.Where(r => r.DoanVienId == q.MemberId).Select(r => new MemberHistoricalRecord {Id=r.Id,SourceUnitId=r.DonViId,RecordedAtUtc=r.NgayHoTro,Summary=r.LoaiPhucLoi,Amount=r.KinhPhiHoTro}),
            "Initiatives" => db.SangKiens.Where(r => r.DoanVienId == q.MemberId).Select(r => new MemberHistoricalRecord {Id=r.Id,SourceUnitId=r.DonViId,RecordedAtUtc=r.CreatedDate,Summary=r.TenDeTai}),
            "Emulations" => db.ThiDuaCongDoans.Where(r => r.DoanVienId == q.MemberId).Select(r => new MemberHistoricalRecord {Id=r.Id,SourceUnitId=r.DonViId,RecordedAtUtc=r.CreatedDate,Summary=r.TenPhongTrao + " · " + r.XepLoai}),
            _ => throw new ArgumentException("Loại lịch sử không hợp lệ.") };
        var items = await rows.OrderByDescending(r => r.RecordedAtUtc).ThenBy(r => r.Id).Skip(offset).Take(51).ToListAsync(ct);
        db.AuditLogs.Add(new AuditLog { EntityName="MemberHistory",RecordId=q.MemberId,Action="READ_HISTORY",UserId=user.UserId.ToString(),CorrelationId=q.Trace });
        await db.SaveChangesAsync(ct);
        var unitIds = items.Where(r => r.SourceUnitId.HasValue).Select(r => r.SourceUnitId!.Value).Distinct().ToList();
        var names = await db.DonViCongDoans.IgnoreQueryFilters().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id,u => u.TenDonVi,ct);
        return new { data=items.Take(50).Select(r => new { r.Id, r.SourceUnitId, sourceUnitName = r.SourceUnitId is Guid unit && names.TryGetValue(unit,out var name) ? name : "—",r.RecordedAtUtc,r.Summary,r.Amount }),hasMore=items.Count>50, note="Chỉ đọc lịch sử cá nhân. Đơn vị phát sinh và quyền sửa chứng từ giữ nguyên; tệp minh chứng áp quyền riêng." };
    }
}
