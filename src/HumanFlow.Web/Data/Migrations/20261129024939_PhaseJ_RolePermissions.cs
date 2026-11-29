using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseJ_RolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.PermissionKey });
                    table.ForeignKey(
                        name: "FK_RolePermissions_HumanFlowRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "HumanFlowRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Permisos iniciales de los roles base existentes (en todos los tenants)
            migrationBuilder.Sql(@"
DECLARE @keys TABLE (PermissionKey nvarchar(100), IsManage bit);
INSERT INTO @keys VALUES
 ('employees.read',0),('employees.manage',1),('leaves.manage',1),('reviews.manage',1),
 ('compensation.read',0),('compensation.manage',1),('contacts.read',0),('contacts.manage',1),
 ('recruitment.read',0),('recruitment.manage',1),('masterdata.read',0),('masterdata.manage',1);

INSERT INTO RolePermissions (RoleId, PermissionKey)
SELECT r.Id, k.PermissionKey
FROM HumanFlowRoles r CROSS JOIN @keys k
WHERE r.IsDeleted = 0 AND (
       r.Name = N'Administrador RRHH'
    OR (r.Name = N'Analista RRHH' AND k.PermissionKey NOT LIKE 'compensation.%')
    OR (r.Name = N'Auditor' AND k.IsManage = 0));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermissions");
        }
    }
}
