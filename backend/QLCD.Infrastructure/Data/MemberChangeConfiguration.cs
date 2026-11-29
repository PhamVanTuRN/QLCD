using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QLCD.Domain.Entities;

namespace QLCD.Infrastructure.Data;

public sealed class MemberChangeConfiguration : IEntityTypeConfiguration<MemberChangeRequest>
{
    public void Configure(EntityTypeBuilder<MemberChangeRequest> e)
    {
        e.ToTable("MemberChangeRequests", t => {
            t.HasCheckConstraint("CK_MemberChange_OpenState", "([IsOpen] = 1 AND [State] IN (1,2,3,5)) OR ([IsOpen] = 0 AND [State] IN (4,6,7,8))");
            t.HasCheckConstraint("CK_MemberChange_Union", "[OrganizationKind] = N'Union'");
            t.HasCheckConstraint("CK_MemberChange_Kind", "[Kind] BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_MemberChange_Target", "([Kind] IN (1,3) AND [DestinationUnitId] IS NOT NULL) OR ([Kind] IN (2,4) AND [DestinationUnitId] IS NULL)");
        });
        e.Property(r => r.OrganizationKind).HasMaxLength(30);
        e.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        e.Property(r => r.Description).HasMaxLength(2000);
        e.Property(r => r.Note).HasMaxLength(500);
        e.Property(r => r.Version).IsConcurrencyToken();
        e.HasIndex(r => r.MemberId).IsUnique().HasFilter("[IsOpen] = 1 AND [IsDeleted] = 0");
        e.HasIndex(r => new { r.State, r.CreatedDate, r.Id });
        e.HasIndex(r => new { r.SourceUnitId, r.State });
        e.HasIndex(r => new { r.DestinationUnitId, r.State });
        e.HasOne<DoanVien>().WithMany().HasForeignKey(r => r.MemberId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<DonViCongDoan>().WithMany().HasForeignKey(r => r.SourceUnitId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<DonViCongDoan>().WithMany().HasForeignKey(r => r.DestinationUnitId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<EvidenceFile>().WithMany().HasForeignKey(r => r.EvidenceFileId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.CreatedByAccountId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.SubmittedByAccountId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.ApprovedByAccountId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.ReceivedByAccountId).OnDelete(DeleteBehavior.Restrict);
    }

    public static void ConfigureRelated(ModelBuilder b)
    {
        b.Entity<MemberChangeEvent>(e => {
            e.Property(r => r.Action).HasMaxLength(30); e.Property(r => r.Comment).HasMaxLength(1000);
            e.HasIndex(r => new { r.RequestId, r.OccurredAtUtc });
            e.HasOne<MemberChangeRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.ActorAccountId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<MembershipPeriod>(e => {
            e.ToTable("MembershipPeriods", t => t.HasCheckConstraint("CK_MembershipPeriod_Range", "[StartedAtUtc] IS NULL OR [EndedAtUtc] IS NULL OR [StartedAtUtc] <= [EndedAtUtc]"));
            e.HasIndex(r => r.MemberId).IsUnique().HasFilter("[EndedAtUtc] IS NULL AND [IsDeleted] = 0");
            e.HasIndex(r => new { r.UnitId, r.StartedAtUtc, r.EndedAtUtc });
            e.HasOne<DoanVien>().WithMany().HasForeignKey(r => r.MemberId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DonViCongDoan>().WithMany().HasForeignKey(r => r.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberChangeRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<MemberOfficeHistory>(e => {
            e.HasIndex(r => new { r.MemberId, r.EndedAtUtc });
            e.HasOne<DoanVien>().WithMany().HasForeignKey(r => r.MemberId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DonViCongDoan>().WithMany().HasForeignKey(r => r.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MemberChangeRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<MemberChangeNotification>(e => {
            e.Property(r => r.Event).HasMaxLength(30);
            e.HasIndex(r => new { r.RecipientAccountId, r.ReadAtUtc, r.CreatedDate });
            e.HasIndex(r => new { r.RequestId, r.RecipientAccountId, r.Event }).IsUnique();
            e.HasOne<MemberChangeRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TaiKhoan>().WithMany().HasForeignKey(r => r.RecipientAccountId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
