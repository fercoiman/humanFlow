using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseK_WorkingTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "WorkingTenantId",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_WorkingTenantId",
                table: "AspNetUsers",
                column: "WorkingTenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Tenants_WorkingTenantId",
                table: "AspNetUsers",
                column: "WorkingTenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Tenants_WorkingTenantId",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_WorkingTenantId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "WorkingTenantId",
                table: "AspNetUsers");
        }
    }
}
