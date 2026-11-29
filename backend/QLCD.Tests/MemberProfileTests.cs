using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QLCD.Application;
using QLCD.Application.Common.Interfaces;
using QLCD.Application.Features.UnionMembers.Commands.CreateUnionMember;
using QLCD.Application.Features.UnionMembers.Commands.UpdateUnionMember;
using QLCD.Application.Features.UnionMembers.Queries.GetUnionMembers;
using QLCD.Application.Features.UnionMembers.Queries.GetUnionMemberDetail;
using QLCD.Application.Features.Welfare.Queries.GetWelfare;
using QLCD.Application.Features.Initiatives.Queries.GetInitiatives;
using QLCD.Domain.Entities;
using QLCD.Domain.Enums;
using QLCD.Infrastructure.Data;
using QLCD.Infrastructure.Services;

namespace QLCD.Tests;

public sealed class MemberProfileTests
{
    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("   ")] [InlineData(" EMP01 ")]
    public async Task OptionalEmployeeCodeRoundTripsThroughCreateReadSearchAndUpdate(string? code)
    {
        await using var f = await Fixture.Open();
        var id = await f.Mediator.Send(f.Input() with { MaNhanVien = code });
        var saved = await f.Db.DoanViens.SingleAsync();
        Assert.Equal(string.IsNullOrWhiteSpace(code) ? null : code.Trim(), saved.MaNhanVien);
        var detail = await f.Mediator.Send(new GetUnionMemberDetailQuery(id));
        Assert.NotNull(detail);
        var list = await f.Mediator.Send(new GetUnionMembersQuery { Search = "Tổng hợp" });
        Assert.Single(list.Items);
        await f.Mediator.Send(new UpdateUnionMemberCommand {
            Id = id, HoTen = saved.HoTen, SoCCCD = saved.SoCCCD, NgaySinh = saved.NgaySinh,
            GioiTinh = saved.GioiTinh, TrinhDoHocVan = "Đại học", MaNhanVien = null,
            MaToCongDoan = saved.MaToCongDoan, NgayVaoCongDoan = saved.NgayVaoCongDoan,
            TrangThai = saved.TrangThai, VaiTro = saved.VaiTro
        });
        Assert.Null(saved.MaNhanVien);
        f.Db.PhucLoiDoanViens.Add(new PhucLoiDoanVien { DoanVienId = id, DonViId = saved.MaToCongDoan, LoaiPhucLoi = "TEST", LyDo = "Tổng hợp" });
        f.Db.SangKiens.Add(new SangKien { DoanVienId = id, DonViId = saved.MaToCongDoan, TenDeTai = "Tổng hợp", LinhVuc = "TEST", CapDeTai = "TEST" });
        await f.Db.SaveChangesAsync();
        Assert.Empty((await f.Mediator.Send(new GetUnionMembersQuery { Search = "missing-code" })).Items);

        Assert.Empty(await f.Mediator.Send(new GetWelfareQuery { Search = "missing-code" }));
        Assert.Empty(await f.Mediator.Send(new GetInitiativesQuery { Search = "missing-code" }));

        // Multiple omitted codes are allowed; CCCD remains unique.
        await f.Mediator.Send(f.Input("000000000102"));
        Assert.Equal(2, await f.Db.DoanViens.CountAsync());
        await Assert.ThrowsAsync<DuplicateMemberException>(() => f.Mediator.Send(f.Input()));
    }

    [Fact]
    public async Task NonEmptyCodesRemainUniqueAndBoundedAndScopeIsEnforced()
    {
        await using var f = await Fixture.Open();
        await f.Mediator.Send(f.Input() with { MaNhanVien = "CODE01" });
        await Assert.ThrowsAsync<DuplicateMemberException>(() => f.Mediator.Send(f.Input("000000000102") with { MaNhanVien = " CODE01 " }));
        await Assert.ThrowsAsync<ValidationException>(() => f.Mediator.Send(f.Input("000000000102") with { MaNhanVien = new string('X', 21) }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Mediator.Send(f.Input("000000000102") with { MaToCongDoan = Guid.NewGuid() }));
        Assert.Equal(1, await f.Db.DoanViens.CountAsync());
    }

    [Fact]
    public async Task RequiredProfileFieldsAndExistingAdmissionRulesCannotBeBypassed()
    {
        await using var f = await Fixture.Open();
        var input = f.Input();
        var omittedGender = JsonSerializer.Deserialize<CreateUnionMemberCommand>("{\"HoTen\":\"Tổng hợp\",\"SoCCCD\":\"000000000103\"}")!;
        Assert.Equal(-1, omittedGender.GioiTinh);
        var invalid = new[] {
            input with { HoTen = " " }, input with { SoCCCD = "" }, input with { GioiTinh = -1 },
            input with { GioiTinh = 3 }, input with { TrinhDoHocVan = null }, input with { TrinhDoHocVan = " " },
            input with { NgaySinh = default }, input with { NgaySinh = new DateTime(2020, 1, 1) },
            input with { MaToCongDoan = Guid.Empty }, input with { NgayVaoCongDoan = default }
        };
        foreach (var request in invalid)
            await Assert.ThrowsAsync<ValidationException>(() => f.Mediator.Send(request));
        Assert.Empty(await f.Db.DoanViens.ToListAsync());
        Assert.Empty(await f.Db.LichSuBienDongs.ToListAsync());
    }

    [ProfileSqlFact]
    public async Task SqlMigrationPreservesLegacyCodesAllowsMultipleNullsAndRejectsDuplicates()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("QLCD_TEST_PROFILE_SQL_CONNECTION")) {
            InitialCatalog = "QLCD_Test_Profile_" + Guid.NewGuid().ToString("N")
        };
        await using var db = new QLCDDbContext(new DbContextOptionsBuilder<QLCDDbContext>().UseSqlServer(builder.ConnectionString).Options);
        try {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261126232448_MemberChangeWorkflow");
            var unit = new DonViCongDoan { TenDonVi = "Đơn vị tổng hợp", LoaiToChuc = LoaiToChuc.CDCS };
            db.DonViCongDoans.Add(unit);
            var old = new DoanVien { HoTen = "Hồ sơ tổng hợp", SoCCCD = "000000000201", MaNhanVien = "LEGACY01", MaToCongDoan = unit.Id };
            db.DoanViens.Add(old); await db.SaveChangesAsync();
            await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
            db.ChangeTracker.Clear();
            Assert.Equal("LEGACY01", (await db.DoanViens.SingleAsync()).MaNhanVien);
            Assert.Equal(old.Id, (await db.DoanViens.SingleAsync()).Id);
            for (var n = 2; n <= 3; n++) db.DoanViens.Add(new DoanVien { HoTen = "Không mã tổng hợp", SoCCCD = $"00000000020{n}", MaToCongDoan = unit.Id });
            await db.SaveChangesAsync();
            Assert.Equal(2, await db.DoanViens.CountAsync(m => m.MaNhanVien == null));
            db.DoanViens.Add(new DoanVien { HoTen = "Trùng mã tổng hợp", SoCCCD = "000000000204", MaNhanVien = "LEGACY01", MaToCongDoan = unit.Id });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            // Downgrade must fail rather than manufacture employee numbers.
            await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync("20261126232448_MemberChangeWorkflow"));
            Assert.Equal(3, await db.DoanViens.CountAsync());
        } finally { await db.Database.EnsureDeletedAsync(); }
        await db.Database.MigrateAsync(); // Empty schema, separately from legacy upgrade.
        try { Assert.False(db.Database.HasPendingModelChanges()); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private ServiceProvider services = null!;
        public QLCDDbContext Db = null!;
        public IMediator Mediator => services.GetRequiredService<IMediator>();
        private Guid unitId;
        public CreateUnionMemberCommand Input(string cccd = "000000000101") => new() {
            HoTen = "Tổng hợp mới", SoCCCD = cccd, GioiTinh = 2, TrinhDoHocVan = "Đại học",
            NgaySinh = new DateTime(1990, 1, 1), NgayVaoCongDoan = new DateTime(2025, 1, 1), MaToCongDoan = unitId
        };
        public static async Task<Fixture> Open()
        {
            var f = new Fixture { Db = new(new DbContextOptionsBuilder<QLCDDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options) };
            var root = new DonViCongDoan { TenDonVi = "CĐCS tổng hợp", LoaiToChuc = LoaiToChuc.CDCS };
            var unit = new DonViCongDoan { TenDonVi = "Tổ tổng hợp", LoaiToChuc = LoaiToChuc.TO_CD_TRUC_THUOC_CDCS, MaParent = root.Id };
            f.unitId = unit.Id; f.Db.DonViCongDoans.AddRange(root, unit); await f.Db.SaveChangesAsync();
            var services = new ServiceCollection(); services.AddLogging(); services.AddApplicationServices();
            services.AddSingleton<IQLCDDbContext>(f.Db); services.AddSingleton<TimeProvider>(TimeProvider.System);
            services.AddSingleton<ICurrentUserService>(new User(unit.Id));
            services.AddTransient<IOrganizationScopeService, OrganizationScopeService>();
            services.AddSingleton<ICertificateLinkPolicy>(new CertificateLinkPolicy(new ConfigurationBuilder().Build()));
            f.services = services.BuildServiceProvider(); return f;
        }
        public async ValueTask DisposeAsync() { await services.DisposeAsync(); await Db.DisposeAsync(); }
    }
    private sealed record User(Guid Unit) : ICurrentUserService
    {
        public Guid? UserId => Guid.Parse("00000000-0000-4000-8000-000000000001");
        public Guid? OrganizationId => Unit; public string? Username => "profile-fixture";
        public string? Role => "TOCD"; public bool IsAdmin => false; public bool IsCdcs => false; public bool IsCdbp => false; public bool IsTocd => true;
    }
}
internal sealed class ProfileSqlFactAttribute : FactAttribute
{
    public ProfileSqlFactAttribute() { if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QLCD_TEST_PROFILE_SQL_CONNECTION"))) Skip = "Requires isolated SQL Server fixture"; }
}
