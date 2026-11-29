using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QLCD.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MemberChangeWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MemberChangeRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationKind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ProposedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EffectiveAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivedByAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EvidenceFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedByAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedByAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberChangeRequests", x => x.Id);
                    table.CheckConstraint("CK_MemberChange_Kind", "[Kind] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_MemberChange_OpenState", "([IsOpen] = 1 AND [State] IN (1,2,3,5)) OR ([IsOpen] = 0 AND [State] IN (4,6,7,8))");
                    table.CheckConstraint("CK_MemberChange_Target", "([Kind] IN (1,3) AND [DestinationUnitId] IS NOT NULL) OR ([Kind] IN (2,4) AND [DestinationUnitId] IS NULL)");
                    table.CheckConstraint("CK_MemberChange_Union", "[OrganizationKind] = N'Union'");
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_DoanViens_MemberId",
                        column: x => x.MemberId,
                        principalTable: "DoanViens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_DonViCongDoans_DestinationUnitId",
                        column: x => x.DestinationUnitId,
                        principalTable: "DonViCongDoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_DonViCongDoans_SourceUnitId",
                        column: x => x.SourceUnitId,
                        principalTable: "DonViCongDoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_EvidenceFiles_EvidenceFileId",
                        column: x => x.EvidenceFileId,
                        principalTable: "EvidenceFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_TaiKhoans_ApprovedByAccountId",
                        column: x => x.ApprovedByAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_TaiKhoans_CreatedByAccountId",
                        column: x => x.CreatedByAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_TaiKhoans_ReceivedByAccountId",
                        column: x => x.ReceivedByAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeRequests_TaiKhoans_SubmittedByAccountId",
                        column: x => x.SubmittedByAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MemberChangeEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberChangeEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberChangeEvents_MemberChangeRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "MemberChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeEvents_TaiKhoans_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MemberChangeNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Event = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberChangeNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberChangeNotifications_MemberChangeRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "MemberChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberChangeNotifications_TaiKhoans_RecipientAccountId",
                        column: x => x.RecipientAccountId,
                        principalTable: "TaiKhoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MemberOfficeHistorys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Office = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberOfficeHistorys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberOfficeHistorys_DoanViens_MemberId",
                        column: x => x.MemberId,
                        principalTable: "DoanViens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberOfficeHistorys_DonViCongDoans_UnitId",
                        column: x => x.UnitId,
                        principalTable: "DonViCongDoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MemberOfficeHistorys_MemberChangeRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "MemberChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MembershipPeriods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPeriods", x => x.Id);
                    table.CheckConstraint("CK_MembershipPeriod_Range", "[StartedAtUtc] IS NULL OR [EndedAtUtc] IS NULL OR [StartedAtUtc] <= [EndedAtUtc]");
                    table.ForeignKey(
                        name: "FK_MembershipPeriods_DoanViens_MemberId",
                        column: x => x.MemberId,
                        principalTable: "DoanViens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipPeriods_DonViCongDoans_UnitId",
                        column: x => x.UnitId,
                        principalTable: "DonViCongDoans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipPeriods_MemberChangeRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "MemberChangeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeEvents_ActorAccountId",
                table: "MemberChangeEvents",
                column: "ActorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeEvents_RequestId_OccurredAtUtc",
                table: "MemberChangeEvents",
                columns: new[] { "RequestId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeNotifications_RecipientAccountId_ReadAtUtc_CreatedDate",
                table: "MemberChangeNotifications",
                columns: new[] { "RecipientAccountId", "ReadAtUtc", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeNotifications_RequestId_RecipientAccountId_Event",
                table: "MemberChangeNotifications",
                columns: new[] { "RequestId", "RecipientAccountId", "Event" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_ApprovedByAccountId",
                table: "MemberChangeRequests",
                column: "ApprovedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_CreatedByAccountId",
                table: "MemberChangeRequests",
                column: "CreatedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_DestinationUnitId_State",
                table: "MemberChangeRequests",
                columns: new[] { "DestinationUnitId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_EvidenceFileId",
                table: "MemberChangeRequests",
                column: "EvidenceFileId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_MemberId",
                table: "MemberChangeRequests",
                column: "MemberId",
                unique: true,
                filter: "[IsOpen] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_ReceivedByAccountId",
                table: "MemberChangeRequests",
                column: "ReceivedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_SourceUnitId_State",
                table: "MemberChangeRequests",
                columns: new[] { "SourceUnitId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_State_CreatedDate_Id",
                table: "MemberChangeRequests",
                columns: new[] { "State", "CreatedDate", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberChangeRequests_SubmittedByAccountId",
                table: "MemberChangeRequests",
                column: "SubmittedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberOfficeHistorys_MemberId_EndedAtUtc",
                table: "MemberOfficeHistorys",
                columns: new[] { "MemberId", "EndedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberOfficeHistorys_RequestId",
                table: "MemberOfficeHistorys",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberOfficeHistorys_UnitId",
                table: "MemberOfficeHistorys",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPeriods_MemberId",
                table: "MembershipPeriods",
                column: "MemberId",
                unique: true,
                filter: "[EndedAtUtc] IS NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPeriods_RequestId",
                table: "MembershipPeriods",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPeriods_UnitId_StartedAtUtc_EndedAtUtc",
                table: "MembershipPeriods",
                columns: new[] { "UnitId", "StartedAtUtc", "EndedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberChangeEvents");

            migrationBuilder.DropTable(
                name: "MemberChangeNotifications");

            migrationBuilder.DropTable(
                name: "MemberOfficeHistorys");

            migrationBuilder.DropTable(
                name: "MembershipPeriods");

            migrationBuilder.DropTable(
                name: "MemberChangeRequests");
        }
    }
}
