using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "inventory");

            migrationBuilder.CreateTable(
                name: "MouvementStock",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CoutUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    SoldeApres = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DocumentReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActeurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    MouvementLieId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MouvementStock", x => x.Id);
                    table.CheckConstraint("CK_MouvementStock_Cout", "[CoutUnitaire] >= 0");
                    table.CheckConstraint("CK_MouvementStock_Quantite", "[Quantite] <> 0");
                    table.CheckConstraint("CK_MouvementStock_Type", "[Type] IN ('EntreeAchat','SortieVente','RetourClient','RetourFournisseur','TransfertSortie','TransfertEntree','Casse','LocationSortie','LocationRetour','AjustementInventaire','ConsommationInterne','ProductionEntree','ProductionSortie','Contrepassation')");
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Contenu = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SurvenuLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EnregistreLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    TraiteLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Tentatives = table.Column<int>(type: "int", nullable: false),
                    DerniereErreur = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SoldeStock",
                schema: "inventory",
                columns: table => new
                {
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CoutMoyenPondere = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DernierMouvementUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoldeStock", x => new { x.SocieteId, x.ArticleId, x.SiteId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_MouvementStock_SocieteId_ArticleId_SiteId_DateUtc",
                schema: "inventory",
                table: "MouvementStock",
                columns: new[] { "SocieteId", "ArticleId", "SiteId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_MouvementStock_Contrepassation",
                schema: "inventory",
                table: "MouvementStock",
                column: "MouvementLieId",
                unique: true,
                filter: "[Type] = 'Contrepassation'");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "inventory",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("inventory"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("inventory", ("MouvementStock", "SocieteId"), ("SoldeStock", "SocieteId")));

            // RM-002 / ADR-0003 : le registre est en ajout seul, même pour du SQL écrit à la main ou un compte trop privilégié.
            migrationBuilder.Sql("""
                CREATE TRIGGER [inventory].[TR_MouvementStock_AjoutSeul] ON [inventory].[MouvementStock]
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    THROW 51000, N'RM-002 : le registre des mouvements de stock est en ajout seul ; corriger par contrepassation.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [inventory].[TR_MouvementStock_AjoutSeul];");
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("inventory"));

            migrationBuilder.DropTable(
                name: "MouvementStock",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "SoldeStock",
                schema: "inventory");
        }
    }
}
