using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarageBalance.Api.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffSalaryMonthOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_staff_salary_rate_periods_StaffMemberId_EffectiveFrom",
                table: "staff_salary_rate_periods");

            migrationBuilder.AddColumn<bool>(
                name: "IsMonthOverride",
                table: "staff_salary_rate_periods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_staff_salary_rate_periods_StaffMemberId_EffectiveFrom_IsMon~",
                table: "staff_salary_rate_periods",
                columns: new[] { "StaffMemberId", "EffectiveFrom", "IsMonthOverride" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_staff_salary_rate_periods_StaffMemberId_EffectiveFrom_IsMon~",
                table: "staff_salary_rate_periods");

            migrationBuilder.Sql("""DELETE FROM staff_salary_rate_periods WHERE "IsMonthOverride" = TRUE;""");

            migrationBuilder.DropColumn(
                name: "IsMonthOverride",
                table: "staff_salary_rate_periods");

            migrationBuilder.CreateIndex(
                name: "IX_staff_salary_rate_periods_StaffMemberId_EffectiveFrom",
                table: "staff_salary_rate_periods",
                columns: new[] { "StaffMemberId", "EffectiveFrom" },
                unique: true);
        }
    }
}
