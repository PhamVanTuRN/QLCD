using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QLCD.Application.Common;
using QLCD.Application.Common.Interfaces;
using QLCD.Application.Features.MemberChanges;
using QLCD.Domain.Entities;
using QLCD.Domain.Enums;
using QLCD.Infrastructure.Data;
using QLCD.Infrastructure.Services;

namespace QLCD.Tests;

public sealed class MemberChangeTests
{
    [Fact]
    public async Task TransferRequiresApprovalAndReceptionAndPreservesHistoricalOwnership()
    {
        await using var f = await Fixture.Create();
        var id = await f.CreateRequest();
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
        await f.Act(id, MemberChangeAction.Submit, f.SourceUser);
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
        Assert.DoesNotContain(await f.Db.MemberChangeNotifications.ToListAsync(), n => n.RecipientAccountId == f.TargetUser.UserId);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => f.Act(id, MemberChangeAction.Receive, f.TargetUser));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Act(id, MemberChangeAction.Approve, f.SourceUser));
        await f.Act(id, MemberChangeAction.Approve, f.Approver);
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
        Assert.Equal(TrangThaiDoanVien.DangSinhHoat, f.Member.TrangThai);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => f.Act(id, MemberChangeAction.Receive, f.OtherUser));
        await f.Act(id, MemberChangeAction.Receive, f.TargetUser);
        Assert.Equal(f.Target.Id, f.Member.MaToCongDoan);
        Assert.Equal(VaiTroCongDoan.DoanVien, f.Member.VaiTro);
        Assert.Equal(f.Source.Id, (await f.Db.TaiChinhCongDoans.SingleAsync()).DonViId);
        Assert.Equal(f.Source.Id, (await f.Db.ThiDuaCongDoans.SingleAsync()).DonViId);
        Assert.Single(await f.Db.LichSuBienDongs.ToListAsync());
        var periods = await f.Db.MembershipPeriods.ToListAsync();
        Assert.Equal(2, periods.Count); Assert.Null(periods.Single(p => p.UnitId == f.Source.Id).StartedAtUtc);
        Assert.Single(periods.Where(p => p.EndedAtUtc == null));
        Assert.Single(await f.Db.MemberOfficeHistorys.ToListAsync());
        Assert.Equal(1, await f.Db.DoanViens.CountAsync());
        var eventsBeforeRetry = await f.Db.MemberChangeEvents.CountAsync();
        await f.Act(id, MemberChangeAction.Receive, f.TargetUser);
        Assert.Equal(eventsBeforeRetry, await f.Db.MemberChangeEvents.CountAsync());
        Assert.True(await f.Db.AuditLogs.AnyAsync(a => a.Action == "MEMBER_CHANGE"));
        Assert.False(await new OrganizationScopeService(f.SourceUser, f.Db).IsMemberInScopeAsync(f.Member.Id));
        Assert.True(await new OrganizationScopeService(f.TargetUser, f.Db).IsMemberInScopeAsync(f.Member.Id));
    }

    [Theory]
    [InlineData(MemberChangeAction.Reject, MemberChangeState.Rejected)]
    [InlineData(MemberChangeAction.Return, MemberChangeState.Returned)]
    [InlineData(MemberChangeAction.Cancel, MemberChangeState.Cancelled)]
    public async Task RefusalReturnOrCancellationDoesNotMoveMember(MemberChangeAction action, MemberChangeState state)
    {
        await using var f = await Fixture.Create(); var id = await f.CreateRequest();
        await f.Act(id, MemberChangeAction.Submit, f.SourceUser);
        await f.Act(id, action, action == MemberChangeAction.Cancel ? f.SourceUser : f.Approver, "Lý do tổng hợp");
        Assert.Equal(state, (await f.Db.MemberChangeRequests.SingleAsync()).State);
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
        Assert.Empty(await f.Db.MembershipPeriods.ToListAsync());
        if (state == MemberChangeState.Returned) {
            await f.Act(id, MemberChangeAction.Submit, f.SourceUser);
            Assert.Equal(MemberChangeState.PendingApproval, (await f.Db.MemberChangeRequests.SingleAsync()).State);
        }
    }

    [Fact]
    public async Task ConflictsInactiveDestinationsAndForgedSourceAreRejected()
    {
        await using var f = await Fixture.Create();
        await Assert.ThrowsAsync<ArgumentException>(() => f.CreateRequest(destination: f.Source.Id));
        f.Target.TrangThai = 0; await f.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<MemberChangeConflictException>(() => f.CreateRequest());
        f.Db.ChangeTracker.Clear(); await f.Db.Entry(f.Target).ReloadAsync(); f.Target.TrangThai = 1; await f.Db.SaveChangesAsync();
        await f.CreateRequest();
        await Assert.ThrowsAsync<MemberChangeConflictException>(() => f.CreateRequest());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Service(f.OtherUser).ExecuteAsync(new MemberChangeCommand { Action = MemberChangeAction.Create, MemberId = f.Member.Id, Kind = MemberChangeKind.Suspend, Reason = "Mẫu" }, default));
    }

    [Fact]
    public async Task ReceptionRefusalAndFutureDatesDoNotChangeCounts()
    {
        await using var f = await Fixture.Create(); var id = await f.CreateRequest();
        await f.Act(id, MemberChangeAction.Submit, f.SourceUser); await f.Act(id, MemberChangeAction.Approve, f.Approver);
        await f.Act(id, MemberChangeAction.RejectReception, f.TargetUser, "Chưa đủ hồ sơ");
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
        Assert.Equal(MemberChangeState.ReceptionRejected, (await f.Db.MemberChangeRequests.SingleAsync()).State);
        var future = await f.CreateRequest(date: DateTime.UtcNow.AddDays(10));
        await f.Act(future, MemberChangeAction.Submit, f.SourceUser); await f.Act(future, MemberChangeAction.Approve, f.Approver);
        await Assert.ThrowsAsync<MemberChangeConflictException>(() => f.Act(future, MemberChangeAction.Receive, f.TargetUser));
        Assert.Equal(f.Source.Id, f.Member.MaToCongDoan);
    }

    [Fact]
    public async Task SuspensionAndRestoreAtSameOrDifferentUnitUseApprovals()
    {
        await using var f = await Fixture.Create();
        var suspend = await f.CreateRequest(MemberChangeKind.Suspend);
        await f.Act(suspend, MemberChangeAction.Submit, f.SourceUser); await f.Act(suspend, MemberChangeAction.Approve, f.Approver);
        Assert.Equal(TrangThaiDoanVien.TamDung, f.Member.TrangThai);
        var restore = await f.CreateRequest(MemberChangeKind.Restore, f.Source.Id);
        await f.Act(restore, MemberChangeAction.Submit, f.SourceUser); await f.Act(restore, MemberChangeAction.Approve, f.Approver);
        Assert.Equal(TrangThaiDoanVien.DangSinhHoat, f.Member.TrangThai);
        suspend = await f.CreateRequest(MemberChangeKind.Suspend);
        await f.Act(suspend, MemberChangeAction.Submit, f.SourceUser); await f.Act(suspend, MemberChangeAction.Approve, f.Approver);
        restore = await f.CreateRequest(MemberChangeKind.Restore);
        await f.Act(restore, MemberChangeAction.Submit, f.SourceUser); await f.Act(restore, MemberChangeAction.Approve, f.Approver);
        Assert.Equal(TrangThaiDoanVien.TamDung, f.Member.TrangThai);
        await f.Act(restore, MemberChangeAction.Receive, f.TargetUser);
        Assert.Equal(f.Target.Id, f.Member.MaToCongDoan);
        Assert.Equal(3, await f.Db.MembershipPeriods.CountAsync());
    }

    [Fact]
    public async Task StaleVersionsAndMissingDecisionReasonsCannotOverwriteWorkflow()
    {
        await using var f = await Fixture.Create(); var id = await f.CreateRequest();
        var oldVersion = (await f.Db.MemberChangeRequests.SingleAsync()).Version;
        await f.Act(id, MemberChangeAction.Submit, f.SourceUser);
        await Assert.ThrowsAsync<MemberChangeConflictException>(() => f.Service(f.SourceUser).ExecuteAsync(new MemberChangeCommand { Id = id, Action = MemberChangeAction.Cancel, Version = oldVersion, Comment = "Mẫu" }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => f.Act(id, MemberChangeAction.Reject, f.Approver));
        Assert.Equal(MemberChangeState.PendingApproval, (await f.Db.MemberChangeRequests.SingleAsync()).State);
    }

    [Fact]
    public async Task DraftIsInvisibleToDestinationAndReadNotificationIsRecipientScoped()
    {
        await using var f = await Fixture.Create(); var id = await f.CreateRequest();
        var target = f.Queries(f.TargetUser);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => target.Handle(new MemberChangeQuery(Id: id), default));
        await f.Act(id, MemberChangeAction.Submit, f.SourceUser); await f.Act(id, MemberChangeAction.Approve, f.Approver);
        var detail = JsonSerializer.SerializeToElement(await target.Handle(new MemberChangeQuery(Id: id), default));
        Assert.Equal(id, detail.GetProperty("item").GetProperty("Id").GetGuid());
        var note = await f.Db.MemberChangeNotifications.FirstAsync(n => n.RecipientAccountId == f.TargetUser.UserId);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => new ReadMemberNotificationHandler(f.Db, f.OtherUser, TimeProvider.System, f.Queries(f.OtherUser)).Handle(new(note.Id), default));
        Assert.True(await new ReadMemberNotificationHandler(f.Db, f.TargetUser, TimeProvider.System, f.Queries(f.TargetUser)).Handle(new(note.Id), default));
    }

    [LifecycleSqlFact]
    public async Task ConcurrentReceptionIsIdempotentAndFailureAfterWriteRollsBackEverythingOnSql()
    {
        var fail = new FailAfterSave(); await using var f = await Fixture.Create(true, fail);
        var id = await f.CreateRequest(); await f.Act(id, MemberChangeAction.Submit, f.SourceUser); await f.Act(id, MemberChangeAction.Approve, f.Approver);
        var version = (await f.Db.MemberChangeRequests.SingleAsync()).Version;
        fail.Armed = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Act(id, MemberChangeAction.Receive, f.TargetUser));
        fail.Armed = false; f.Db.ChangeTracker.Clear();
        Assert.Equal(f.Source.Id, (await f.Db.DoanViens.SingleAsync()).MaToCongDoan);
        Assert.Empty(await f.Db.MembershipPeriods.ToListAsync()); Assert.Empty(await f.Db.LichSuBienDongs.ToListAsync());
        Assert.Equal(MemberChangeState.PendingReception, (await f.Db.MemberChangeRequests.AsNoTracking().SingleAsync()).State);
        f.Db.ChangeTracker.Clear();
        await using var firstReceiver = new QLCDDbContext(f.Options);
        await using var second = new QLCDDbContext(f.Options);
        var secondService = f.Service(f.TargetUser, second);
        await Task.WhenAll(f.Service(f.TargetUser, firstReceiver).ExecuteAsync(new MemberChangeCommand { Id = id, Version = version, Action = MemberChangeAction.Receive }, default),
            secondService.ExecuteAsync(new MemberChangeCommand { Id = id, Version = version, Action = MemberChangeAction.Receive }, default));
        f.Db.ChangeTracker.Clear();
        Assert.Single(await f.Db.LichSuBienDongs.ToListAsync()); Assert.Equal(2, await f.Db.MembershipPeriods.CountAsync());
        Assert.Single(await f.Db.MemberChangeEvents.Where(e => e.Action == "Receive").ToListAsync());
    }

    [Fact]
    public async Task EvidenceRemainsScopedAndIsLinkedToDraftAtomically()
    {
        await using var f = await Fixture.Create();
        var file = new EvidenceFile { OriginalFileName="fixture.pdf",StoredFileName="fixture.pdf",FileExtension=".pdf",ContentType="application/pdf",StoragePath="synthetic",ModuleName="MemberChanges",OrganizationId=f.Source.Id,UploadedByUserId=f.SourceUser.UserId!.Value,ContentValidated=true };
        f.Db.EvidenceFiles.Add(file); await f.Db.SaveChangesAsync();
        var id = await f.Service(f.SourceUser).ExecuteAsync(new MemberChangeCommand { MemberId=f.Member.Id,Kind=MemberChangeKind.InternalTransfer,DestinationUnitId=f.Target.Id,Reason="Minh chứng tổng hợp",EvidenceFileId=file.Id,Action=MemberChangeAction.Create },default);
        Assert.Equal(id,file.RelatedEntityId);
        var targetScope = new OrganizationScopeService(f.TargetUser,f.Db);
        var access = new EvidenceLinks(f.Db,f.TargetUser,targetScope,TimeProvider.System);
        Assert.False(await access.CanAccessAsync(file,default));
        await f.Act(id,MemberChangeAction.Submit,f.SourceUser);
        await f.Act(id,MemberChangeAction.Approve,f.Approver);
        Assert.True(await access.CanAccessAsync(file,default));
    }

    [LifecycleSqlFact]
    public async Task UpgradePreservesLegacyMemberAndDoesNotInventResidenceHistory()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("QLCD_TEST_LIFECYCLE_SQL_CONNECTION")) { InitialCatalog="QLCD_Test_Lifecycle_Upgrade_"+Guid.NewGuid().ToString("N") };
        await using var db = new QLCDDbContext(new DbContextOptionsBuilder<QLCDDbContext>().UseSqlServer(connection.ConnectionString).Options);
        try {
            await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db.Database).MigrateAsync("20261126100244_GuardScopedWrites");
            var unit = new DonViCongDoan { TenDonVi="Đơn vị lịch sử tổng hợp",LoaiToChuc=LoaiToChuc.TO_CD_TRUC_THUOC_CDCS,TrangThai=1 };
            var member = new DoanVien { HoTen="Hồ sơ cũ tổng hợp",SoCCCD="000000000019",MaNhanVien="LEGACY019",MaToCongDoan=unit.Id };
            db.DonViCongDoans.Add(unit);db.DoanViens.Add(member);await db.SaveChangesAsync();
            await db.Database.MigrateAsync();await db.Database.MigrateAsync();db.ChangeTracker.Clear();
            var saved = await db.DoanViens.SingleAsync(); Assert.Equal(member.Id,saved.Id);Assert.Equal(unit.Id,saved.MaToCongDoan);
            Assert.Empty(await db.MembershipPeriods.ToListAsync());Assert.Empty(await db.MemberChangeRequests.ToListAsync());
            Assert.False(db.Database.HasPendingModelChanges());
        } finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task OverdueReminderIsDurableScopedAndNeverAutoApproves()
    {
        await using var f = await Fixture.Create(); var id = await f.CreateRequest();
        await f.Act(id,MemberChangeAction.Submit,f.SourceUser);
        var request=await f.Db.MemberChangeRequests.SingleAsync();request.UpdatedDate=DateTime.UtcNow.AddDays(-10);await f.Db.SaveChangesAsync();
        var reminders=new RemindOverdueMemberChangesHandler(f.Db,TimeProvider.System,new MemberChangePolicy(7));
        Assert.Equal(1,await reminders.Handle(new(),default));Assert.Equal(0,await reminders.Handle(new(),default));
        var notes=await f.Db.MemberChangeNotifications.Where(n=>n.Event=="Overdue").ToListAsync();
        Assert.Single(notes);Assert.Equal(f.Approver.UserId,notes[0].RecipientAccountId);
        Assert.Equal(MemberChangeState.PendingApproval,request.State);Assert.Equal(f.Source.Id,f.Member.MaToCongDoan);
    }

    [Fact]
    public async Task ReportsAndPersonalHistoryRespectCurrentCountsAndOriginalUnits()
    {
        await using var f = await Fixture.Create();
        var report = new MemberChangeReportHandler(f.Db,new OrganizationScopeService(f.Approver,f.Db),f.Approver,f.Queries(f.Approver),TimeProvider.System);
        var id=await f.CreateRequest(); await f.Act(id,MemberChangeAction.Submit,f.SourceUser);
        var pending=JsonSerializer.SerializeToElement(await report.Handle(new(),default));Assert.Equal(1,pending.GetProperty("active").GetInt32());Assert.Equal(1,pending.GetProperty("pendingTransfer").GetInt32());
        await f.Act(id,MemberChangeAction.Approve,f.Approver);await f.Act(id,MemberChangeAction.Receive,f.TargetUser);
        var saved=JsonSerializer.SerializeToElement(await report.Handle(new(),default));Assert.Equal(1,saved.GetProperty("active").GetInt32());Assert.Equal(0,saved.GetProperty("pendingTransfer").GetInt32());
        var records=new MemberPersonalHistoryHandler(f.Db,new OrganizationScopeService(f.TargetUser,f.Db),f.TargetUser);
        var history=JsonSerializer.Serialize(await records.Handle(new(f.Member.Id,"Finance"),default));Assert.Contains(f.Source.Id.ToString(),history);
        var past=JsonSerializer.SerializeToElement(await report.Handle(new(DateTime.UtcNow.AddDays(-1)),default));Assert.True(past.GetProperty("incompleteHistory").GetBoolean());Assert.Empty(past.GetProperty("counts").EnumerateArray());
    }

    [Fact]
    public async Task LegacyRestoredStateIsCountedConsistentlyInDashboardAndTree()
    {
        await using var f=await Fixture.Create();f.Member.TrangThai=TrangThaiDoanVien.KhoiPhuc;await f.Db.SaveChangesAsync();
        var scope=new OrganizationScopeService(f.Approver,f.Db);
        var stats=await new QLCD.Application.Features.UnionUnits.Queries.GetUnionStats.GetUnionStatsQueryHandler(f.Db,f.Approver,scope,TimeProvider.System).Handle(new(),default);
        var tree=await new QLCD.Application.Features.UnionUnits.Queries.GetUnionUnitsTree.GetUnionUnitsTreeQueryHandler(f.Db,f.Approver,scope).Handle(new(),default);
        Assert.Equal(1,stats.TongDoanVien);
        Assert.Equal(1,tree!.SoDoanVien);
    }

    [Fact]
    public async Task DepartmentReceiverOnlyReceivesForAnAssignedChild()
    {
        await using var f=await Fixture.Create();
        var department=new DonViCongDoan {TenDonVi="CĐBP đích tổng hợp",LoaiToChuc=LoaiToChuc.CDBP,MaParent=f.Target.MaParent,Level=2,TrangThai=1};
        f.Db.DonViCongDoans.Add(department);f.Target.MaParent=department.Id;f.Target.LoaiToChuc=LoaiToChuc.TO_CD_THUOC_CDBP;f.Target.Level=3;
        var manager=new Actor("CDBP",department.Id);
        f.Db.TaiKhoans.Add(new TaiKhoan {Id=manager.UserId!.Value,Username="receiver_fixture",HoTen="Quản lý tổng hợp",PasswordHash="unused",VaiTro="CDBP",OrganizationId=department.Id,TrangThai=true});await f.Db.SaveChangesAsync();
        var id=await f.CreateRequest();await f.Act(id,MemberChangeAction.Submit,f.SourceUser);await f.Act(id,MemberChangeAction.Approve,f.Approver);
        await Assert.ThrowsAsync<KeyNotFoundException>(()=>f.Act(id,MemberChangeAction.Receive,f.OtherUser));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>f.Act(id,MemberChangeAction.Receive,f.SourceUser));
        Assert.True(await f.Db.MemberChangeNotifications.AnyAsync(n=>n.RecipientAccountId==manager.UserId));
        await f.Act(id,MemberChangeAction.Receive,manager);Assert.Equal(f.Target.Id,f.Member.MaToCongDoan);
    }

    [Fact]
    public async Task RestoreSameLegacyDepartmentDoesNotRequireReassigningAnExistingMembership()
    {
        await using var f=await Fixture.Create();f.Source.LoaiToChuc=LoaiToChuc.CDBP;
        f.Db.DonViCongDoans.Add(new DonViCongDoan {TenDonVi="Tổ mới tổng hợp",LoaiToChuc=LoaiToChuc.TO_CD_THUOC_CDBP,MaParent=f.Source.Id,Level=3,TrangThai=1});
        f.Member.TrangThai=TrangThaiDoanVien.TamDung;await f.Db.SaveChangesAsync();
        var restore=await f.CreateRequest(MemberChangeKind.Restore,f.Source.Id);
        await f.Act(restore,MemberChangeAction.Submit,f.SourceUser);await f.Act(restore,MemberChangeAction.Approve,f.Approver);
        Assert.Equal(f.Source.Id,f.Member.MaToCongDoan);Assert.Equal(TrangThaiDoanVien.DangSinhHoat,f.Member.TrangThai);
    }

    [Fact]
    public async Task ExternalTransferIsNotResignationAndPreservesTheProfile()
    {
        await using var f=await Fixture.Create();var id=await f.CreateRequest(MemberChangeKind.TransferOut);
        await f.Act(id,MemberChangeAction.Submit,f.SourceUser);await f.Act(id,MemberChangeAction.Approve,f.Approver);
        Assert.Equal(TrangThaiDoanVien.ChuyenDi,f.Member.TrangThai);Assert.Equal(f.Source.Id,f.Member.MaToCongDoan);
        var history=await f.Db.LichSuBienDongs.SingleAsync();Assert.Equal(LoaiBienDong.ChuyenSinhHoat,history.LoaiBienDong);Assert.Null(history.DenToCongDoanId);
        Assert.Equal(1,await f.Db.DoanViens.CountAsync());
    }

    [Fact]
    public async Task TransferredOutProfileCannotBeEditedOrArchivedByItsFormerUnit()
    {
        await using var f=await Fixture.Create();f.Member.TrangThai=TrangThaiDoanVien.ChuyenDi;await f.Db.SaveChangesAsync();
        var scope=new OrganizationScopeService(f.Approver,f.Db);
        var update=new QLCD.Application.Features.UnionMembers.Commands.UpdateUnionMember.UpdateUnionMemberCommandHandler(f.Db,scope,new EmptyCertificatePolicy());
        await Assert.ThrowsAsync<ArgumentException>(()=>update.Handle(new() {Id=f.Member.Id,HoTen=f.Member.HoTen,SoCCCD=f.Member.SoCCCD,MaNhanVien=f.Member.MaNhanVien,MaToCongDoan=f.Source.Id,TrangThai=TrangThaiDoanVien.ChuyenDi},default));
        var archive=new QLCD.Application.Features.UnionMembers.Commands.DeleteUnionMember.DeleteUnionMemberCommandHandler(f.Db,scope);
        await Assert.ThrowsAsync<ArgumentException>(()=>archive.Handle(new(f.Member.Id),default));Assert.False(f.Member.IsDeleted);
    }
    private sealed class EmptyCertificatePolicy : ICertificateLinkPolicy { public string? AllowedUrl(string? candidate)=>null; }

    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public bool Armed;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
        { if (Armed) throw new InvalidOperationException("Synthetic failure after write"); return ValueTask.FromResult(result); }
    }
    private sealed class Fixture : IAsyncDisposable
    {
        public required QLCDDbContext Db; public required DbContextOptions<QLCDDbContext> Options; private bool sql;
        public readonly DonViCongDoan Source = new() { TenDonVi = "Tổ nguồn tổng hợp", LoaiToChuc = LoaiToChuc.TO_CD_TRUC_THUOC_CDCS, Level = 2, TrangThai = 1 };
        public readonly DonViCongDoan Target = new() { TenDonVi = "Tổ đích tổng hợp", LoaiToChuc = LoaiToChuc.TO_CD_TRUC_THUOC_CDCS, Level = 2, TrangThai = 1 };
        public readonly DonViCongDoan Other = new() { TenDonVi = "Tổ khác tổng hợp", LoaiToChuc = LoaiToChuc.TO_CD_TRUC_THUOC_CDCS, Level = 2, TrangThai = 1 };
        public DoanVien Member = null!;
        public Actor SourceUser = null!, TargetUser = null!, OtherUser = null!, Approver = null!;
        public static async Task<Fixture> Create(bool sql = false, IInterceptor? interceptor = null)
        {
            sql = sql || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QLCD_TEST_LIFECYCLE_SQL_CONNECTION"));
            var options = new DbContextOptionsBuilder<QLCDDbContext>();
            if (sql) {
                var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("QLCD_TEST_LIFECYCLE_SQL_CONNECTION")) { InitialCatalog = "QLCD_Test_Lifecycle_" + Guid.NewGuid().ToString("N") };
                options.UseSqlServer(connection.ConnectionString);
            } else options.UseInMemoryDatabase(Guid.NewGuid().ToString());
            if (interceptor is not null) options.AddInterceptors(interceptor);
            var f = new Fixture { Options = options.Options, Db = new QLCDDbContext(options.Options), sql = sql };
            if (sql) await f.Db.Database.MigrateAsync(); else await f.Db.Database.EnsureCreatedAsync();
            var root = new DonViCongDoan { TenDonVi = "CĐCS tổng hợp", LoaiToChuc = LoaiToChuc.CDCS, Level = 1, TrangThai = 1 };
            f.Source.MaParent = f.Target.MaParent = f.Other.MaParent = root.Id;
            f.Db.DonViCongDoans.AddRange(root,f.Source,f.Target,f.Other);
            f.SourceUser = new("TOCD",f.Source.Id); f.TargetUser = new("TOCD",f.Target.Id); f.OtherUser = new("TOCD",f.Other.Id); f.Approver = new("CDCS",root.Id);
            foreach (var actor in new[] {f.SourceUser,f.TargetUser,f.OtherUser,f.Approver}) f.Db.TaiKhoans.Add(new TaiKhoan { Id = actor.UserId!.Value, Username = actor.UserId.ToString()!, HoTen = "Tài khoản tổng hợp", PasswordHash = "unused-fixture", VaiTro = actor.Role!, OrganizationId = actor.OrganizationId, TrangThai = true });
            f.Member = new DoanVien { HoTen = "Đoàn viên tổng hợp", SoCCCD = "000000000001", MaNhanVien = "SYNTH001", MaToCongDoan = f.Source.Id, VaiTro = VaiTroCongDoan.ToTruong, TrangThai = TrangThaiDoanVien.DangSinhHoat };
            f.Db.DoanViens.Add(f.Member);
            f.Db.TaiChinhCongDoans.Add(new TaiChinhCongDoan { DonViId=f.Source.Id, DoanVienId=f.Member.Id, LoaiGiaoDich="THU_DOAN_PHI", NguoiGiaoDich="Tổng hợp", SoTien=100 });
            f.Db.ThiDuaCongDoans.Add(new ThiDuaCongDoan { DonViId=f.Source.Id, DoanVienId=f.Member.Id, TenPhongTrao="Tổng hợp", XepLoai="TOT" });
            await f.Db.SaveChangesAsync(); return f;
        }
        public MemberChangeService Service(Actor actor, QLCDDbContext? db = null) { db ??= Db; var scope = new OrganizationScopeService(actor,db); return new(db,scope,actor,new EvidenceLinks(db,actor,scope,TimeProvider.System),TimeProvider.System); }
        public MemberChangeQueryHandler Queries(Actor actor) => new(Db,new OrganizationScopeService(actor,Db),actor,Service(actor),TimeProvider.System);
        public Task<Guid> CreateRequest(MemberChangeKind kind = MemberChangeKind.InternalTransfer, Guid? destination = null, DateTime? date = null) => Service(SourceUser).ExecuteAsync(new MemberChangeCommand { Action = MemberChangeAction.Create, MemberId = Member.Id, Kind = kind, Reason = "Lý do tổng hợp", DestinationUnitId = kind is MemberChangeKind.Suspend or MemberChangeKind.TransferOut ? null : destination ?? Target.Id, ProposedDate = date }, default);
        public async Task<Guid> Act(Guid id, MemberChangeAction action, Actor actor, string? comment = null) => await Service(actor).ExecuteAsync(new MemberChangeCommand { Id=id, Action=action, Version=(await Db.MemberChangeRequests.SingleAsync(r=>r.Id==id)).Version, Comment=comment },default);
        public async ValueTask DisposeAsync() { if(sql) await Db.Database.EnsureDeletedAsync(); await Db.DisposeAsync(); }
    }
    private sealed record Actor(string? Role, Guid? OrganizationId) : ICurrentUserService
    {
        public Guid? UserId {get;} = Guid.NewGuid(); public string? Username => "synthetic";
        public bool IsAdmin => Role=="ADMIN"; public bool IsCdcs=>Role=="CDCS"; public bool IsCdbp=>Role=="CDBP"; public bool IsTocd=>Role=="TOCD";
    }
}
internal sealed class LifecycleSqlFactAttribute : FactAttribute
{
    public LifecycleSqlFactAttribute() { if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QLCD_TEST_LIFECYCLE_SQL_CONNECTION"))) Skip="Requires isolated SQL Server fixture"; }
}
