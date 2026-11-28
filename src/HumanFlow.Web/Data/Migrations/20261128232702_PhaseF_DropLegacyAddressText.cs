using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseF_DropLegacyAddressText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Completar las FK de domicilio desde el texto libre antes de eliminarlo.
            // Solo se completan FK vacías y solo con coincidencias únicas dentro del tenant
            // (sin distinguir mayúsculas ni acentos). Lo que no coincide se descarta.

            // País: por nombre o código ISO
            migrationBuilder.Sql(@"
UPDATE e SET e.CountryId = m.Id
FROM Employees e
CROSS APPLY (
    SELECT CAST(MIN(CAST(c.Id AS nvarchar(36))) AS uniqueidentifier) AS Id
    FROM Countries c
    WHERE c.TenantId = e.TenantId AND c.IsDeleted = 0
      AND (c.Name    COLLATE Latin1_General_CI_AI = LTRIM(RTRIM(e.AddressCountry)) COLLATE Latin1_General_CI_AI
        OR c.IsoCode COLLATE Latin1_General_CI_AI = LTRIM(RTRIM(e.AddressCountry)) COLLATE Latin1_General_CI_AI)
    HAVING COUNT(*) = 1
) m
WHERE e.CountryId IS NULL AND NULLIF(LTRIM(RTRIM(e.AddressCountry)), '') IS NOT NULL;");

            // Ciudad: por nombre dentro del país; la provincia desempata homónimos
            migrationBuilder.Sql(@"
UPDATE e SET e.CityId = COALESCE(byName.Id, byState.Id)
FROM Employees e
OUTER APPLY (
    SELECT CAST(MIN(CAST(c.Id AS nvarchar(36))) AS uniqueidentifier) AS Id
    FROM Cities c
    WHERE c.TenantId = e.TenantId AND c.CountryId = e.CountryId AND c.IsDeleted = 0
      AND c.Name COLLATE Latin1_General_CI_AI = LTRIM(RTRIM(e.AddressCity)) COLLATE Latin1_General_CI_AI
    HAVING COUNT(*) = 1
) byName
OUTER APPLY (
    SELECT CAST(MIN(CAST(c.Id AS nvarchar(36))) AS uniqueidentifier) AS Id
    FROM Cities c
    WHERE c.TenantId = e.TenantId AND c.CountryId = e.CountryId AND c.IsDeleted = 0
      AND c.Name      COLLATE Latin1_General_CI_AI = LTRIM(RTRIM(e.AddressCity))  COLLATE Latin1_General_CI_AI
      AND c.StateName COLLATE Latin1_General_CI_AI = LTRIM(RTRIM(e.AddressState)) COLLATE Latin1_General_CI_AI
    HAVING COUNT(*) = 1
) byState
WHERE e.CityId IS NULL AND e.CountryId IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(e.AddressCity)), '') IS NOT NULL
  AND COALESCE(byName.Id, byState.Id) IS NOT NULL;");

            // Localidad: solo si el código postal coincide con una única localidad de la ciudad
            migrationBuilder.Sql(@"
UPDATE e SET e.LocalityId = m.Id
FROM Employees e
CROSS APPLY (
    SELECT CAST(MIN(CAST(l.Id AS nvarchar(36))) AS uniqueidentifier) AS Id
    FROM Localities l
    WHERE l.TenantId = e.TenantId AND l.CityId = e.CityId AND l.IsDeleted = 0
      AND REPLACE(l.PostalCode, ' ', '') COLLATE Latin1_General_CI_AI
        = REPLACE(e.AddressPostalCode, ' ', '') COLLATE Latin1_General_CI_AI
    HAVING COUNT(*) = 1
) m
WHERE e.LocalityId IS NULL AND e.CityId IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(e.AddressPostalCode)), '') IS NOT NULL;");

            migrationBuilder.DropColumn(
                name: "AddressCity",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "AddressCountry",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "AddressPostalCode",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "AddressState",
                table: "Employees");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AddressCity",
                table: "Employees",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressCountry",
                table: "Employees",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressPostalCode",
                table: "Employees",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressState",
                table: "Employees",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);
        }
    }
}
