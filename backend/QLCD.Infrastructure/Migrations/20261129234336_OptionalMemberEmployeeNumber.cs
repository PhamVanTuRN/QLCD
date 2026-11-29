using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QLCD.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OptionalMemberEmployeeNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DoanViens_MaNhanVien",
                table: "DoanViens");

            migrationBuilder.AlterColumn<string>(
                name: "MaNhanVien",
                table: "DoanViens",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.CreateIndex(
                name: "IX_DoanViens_MaNhanVien",
                table: "DoanViens",
                column: "MaNhanVien",
                unique: true,
                filter: "[MaNhanVien] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [DoanViens] WHERE [MaNhanVien] IS NULL) THROW 51002, 'Cannot downgrade while members have no employee number. Restore or reconcile explicitly.', 1;");
            migrationBuilder.DropIndex(
                name: "IX_DoanViens_MaNhanVien",
                table: "DoanViens");

            migrationBuilder.AlterColumn<string>(
                name: "MaNhanVien",
                table: "DoanViens",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DoanViens_MaNhanVien",
                table: "DoanViens",
                column: "MaNhanVien",
                unique: true);
        }
    }
}
