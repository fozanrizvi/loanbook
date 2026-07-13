using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loanbook.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialFacilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "facilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    commitment = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    rate_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fixed_annual_rate = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    floating_benchmark_index = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    floating_spread_bps = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    day_count = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    payment_frequency = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amortization = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origination_date = table.Column<DateOnly>(type: "date", nullable: false),
                    maturity_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facilities", x => x.id);
                    table.CheckConstraint("ck_facilities_commitment_positive", "commitment > 0");
                    table.CheckConstraint("ck_facilities_dates", "maturity_date > origination_date");
                    table.CheckConstraint("ck_facilities_rate_shape", "(rate_type = 'Fixed' AND fixed_annual_rate IS NOT NULL AND floating_benchmark_index IS NULL AND floating_spread_bps IS NULL) OR (rate_type = 'Floating' AND fixed_annual_rate IS NULL AND floating_benchmark_index IS NOT NULL AND floating_spread_bps IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "facility_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_events", x => x.id);
                    table.CheckConstraint("ck_facility_events_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "FK_facility_events_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_facility_events_facility_id_date",
                table: "facility_events",
                columns: new[] { "facility_id", "date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facility_events");

            migrationBuilder.DropTable(
                name: "facilities");
        }
    }
}
