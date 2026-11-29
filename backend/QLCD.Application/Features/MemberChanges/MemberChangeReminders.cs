using System.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using QLCD.Application.Common.Interfaces;
using QLCD.Domain.Entities;
using QLCD.Domain.Security;

namespace QLCD.Application.Features.MemberChanges;

// Internal system command; no HTTP route accepts it as a user operation.
public record RemindOverdueMemberChanges : IRequest<int>;
public sealed class RemindOverdueMemberChangesHandler(IQLCDDbContext db, TimeProvider clock, MemberChangePolicy policy) : IRequestHandler<RemindOverdueMemberChanges,int>
{
    public async Task<int> Handle(RemindOverdueMemberChanges command, CancellationToken ct)
    {
        var days = Math.Clamp(policy.DueDays, 1, 365);
        var cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-days);
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var rows = await db.MemberChangeRequests.AsNoTracking().Where(r => (r.State == MemberChangeState.PendingApproval || r.State == MemberChangeState.PendingReception)
            && (r.UpdatedDate ?? r.CreatedDate) < cutoff && !db.MemberChangeNotifications.Any(n => n.RequestId == r.Id && n.Event == "Overdue"))
            .OrderBy(r => r.CreatedDate).Take(200).ToListAsync(ct);
        foreach (var request in rows)
        {
            var targetParent = await db.DonViCongDoans.Where(u => u.Id == request.DestinationUnitId).Select(u => u.MaParent).FirstOrDefaultAsync(ct);
            var ids = await db.TaiKhoans.Where(a => a.TrangThai && (a.VaiTro == SecurityRoles.Central
                || (request.State == MemberChangeState.PendingReception && (a.OrganizationId == request.DestinationUnitId
                    || (a.VaiTro == SecurityRoles.Department && a.OrganizationId == targetParent)))))
                .Select(a => a.Id).ToListAsync(ct);
            foreach (var actor in ids) db.MemberChangeNotifications.Add(new MemberChangeNotification { RequestId=request.Id, RecipientAccountId=actor, Event="Overdue" });
        }
        await db.SaveChangesAsync(ct); if(transaction is not null) await transaction.CommitAsync(ct);
        return rows.Count;
    }
}
