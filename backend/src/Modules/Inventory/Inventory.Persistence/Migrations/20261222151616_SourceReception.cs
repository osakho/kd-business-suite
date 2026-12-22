using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KdBusiness.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SourceReception : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_MouvementStock_Source",
                schema: "inventory",
                table: "MouvementStock",
                columns: new[] { "DocumentType", "DocumentReference", "ArticleId", "SiteId" },
                unique: true,
                filter: "[DocumentType] = 'Reception'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_MouvementStock_Source",
                schema: "inventory",
                table: "MouvementStock");
        }
    }
}
