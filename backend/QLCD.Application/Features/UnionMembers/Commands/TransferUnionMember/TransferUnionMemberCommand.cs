using System.ComponentModel.DataAnnotations;
using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using QLCD.Application.Common;
using QLCD.Application.Common.Interfaces;
using QLCD.Domain.Security;
using QLCD.Domain.Entities;
using QLCD.Domain.Enums;

namespace QLCD.Application.Features.UnionMembers.Commands.TransferUnionMember;

public record TransferUnionMemberCommand : IRequest<bool>
{
    [System.Text.Json.Serialization.JsonIgnore] public string? Trace { get; init; }
    public Guid DoanVienId { get; init; }
    public Guid DenToCongDoanId { get; init; }
    [Required, StringLength(500)]
    public required string LyDo { get; init; }
    public DateTime NgayHieuLuc { get; init; }
    [StringLength(500)]
    public string? FileMinhChungUrl { get; init; }
}

// v1 compatibility: accepts the existing payload but submits an approval request.
public class TransferUnionMemberCommandHandler(IQLCDDbContext context, IOrganizationScopeService scope,
    ICurrentUserService user, EvidenceLinks evidence) : IRequestHandler<TransferUnionMemberCommand, bool>
{
    public async Task<bool> Handle(TransferUnionMemberCommand request, CancellationToken ct)
    {
        if (user.Role is not (SecurityRoles.Admin or SecurityRoles.Central or SecurityRoles.Department))
            throw new UnauthorizedAccessException();
        Guid? evidenceId = null;
        if (!string.IsNullOrWhiteSpace(request.FileMinhChungUrl))
            evidenceId = Guid.TryParse(request.FileMinhChungUrl, out var id) ? id : throw new ArgumentException("Minh chứng không hợp lệ.");
        await new QLCD.Application.Features.MemberChanges.MemberChangeService(context, scope, user, evidence, TimeProvider.System)
            .ExecuteAsync(new QLCD.Application.Features.MemberChanges.MemberChangeCommand {
                Trace = request.Trace, MemberId = request.DoanVienId, DestinationUnitId = request.DenToCongDoanId,
                Kind = MemberChangeKind.InternalTransfer, Reason = request.LyDo, ProposedDate = request.NgayHieuLuc,
                EvidenceFileId = evidenceId, Action = QLCD.Application.Features.MemberChanges.MemberChangeAction.CreateAndSubmit
            }, ct);
        return true;
    }
}
