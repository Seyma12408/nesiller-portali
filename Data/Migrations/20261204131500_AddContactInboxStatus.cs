using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Nesiller.Data.Migrations;

[DbContext(typeof(PortalDb))]
[Migration("20261204131500_AddContactInboxStatus")]
public sealed class AddContactInboxStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>("Read", "ContactMessages", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<bool>("Archived", "ContactMessages", type: "boolean", nullable: false, defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("Read", "ContactMessages");
        migrationBuilder.DropColumn("Archived", "ContactMessages");
    }
}
