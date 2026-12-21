using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Catalog.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "Categorie",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Libelle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categorie", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Categorie_Categorie_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "catalog",
                        principalTable: "Categorie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "catalog",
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
                name: "Unite",
                schema: "catalog",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Libelle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Unite", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Article",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CodeBarres = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Designation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CategorieId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UniteBase = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    SeuilAlerte = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    SeuilCritique = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    TauxTaxe = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Article", x => x.Id);
                    table.CheckConstraint("CK_Article_Seuils", "[SeuilAlerte] IS NULL OR [SeuilCritique] IS NULL OR [SeuilCritique] <= [SeuilAlerte]");
                    table.CheckConstraint("CK_Article_Statut", "[Statut] IN ('Actif','Suspendu','Archive')");
                    table.ForeignKey(
                        name: "FK_Article_Categorie_CategorieId",
                        column: x => x.CategorieId,
                        principalSchema: "catalog",
                        principalTable: "Categorie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Article_Unite_UniteBase",
                        column: x => x.UniteBase,
                        principalSchema: "catalog",
                        principalTable: "Unite",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConversionUnite",
                schema: "catalog",
                columns: table => new
                {
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Unite = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacteurVersBase = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversionUnite", x => new { x.ArticleId, x.Unite });
                    table.CheckConstraint("CK_ConversionUnite_Facteur", "[FacteurVersBase] > 0");
                    table.ForeignKey(
                        name: "FK_ConversionUnite_Article_ArticleId",
                        column: x => x.ArticleId,
                        principalSchema: "catalog",
                        principalTable: "Article",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConversionUnite_Unite_Unite",
                        column: x => x.Unite,
                        principalSchema: "catalog",
                        principalTable: "Unite",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrixArticle",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Valeur = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    DebutUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    FinUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DefiniParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrixArticle", x => x.Id);
                    table.CheckConstraint("CK_PrixArticle_Periode", "[FinUtc] IS NULL OR [FinUtc] > [DebutUtc]");
                    table.CheckConstraint("CK_PrixArticle_Type", "[Type] IN ('AchatReference','VenteDetail','VenteGros','VentePro')");
                    table.CheckConstraint("CK_PrixArticle_Valeur", "[Valeur] >= 0");
                    table.ForeignKey(
                        name: "FK_PrixArticle_Article_ArticleId",
                        column: x => x.ArticleId,
                        principalSchema: "catalog",
                        principalTable: "Article",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Article_CategorieId",
                schema: "catalog",
                table: "Article",
                column: "CategorieId");

            migrationBuilder.CreateIndex(
                name: "IX_Article_SocieteId_CodeBarres",
                schema: "catalog",
                table: "Article",
                columns: new[] { "SocieteId", "CodeBarres" },
                unique: true,
                filter: "[CodeBarres] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Article_SocieteId_Sku",
                schema: "catalog",
                table: "Article",
                columns: new[] { "SocieteId", "Sku" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Article_UniteBase",
                schema: "catalog",
                table: "Article",
                column: "UniteBase");

            migrationBuilder.CreateIndex(
                name: "IX_Categorie_ParentId",
                schema: "catalog",
                table: "Categorie",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Categorie_SocieteId_ParentId_Libelle",
                schema: "catalog",
                table: "Categorie",
                columns: new[] { "SocieteId", "ParentId", "Libelle" },
                unique: true,
                filter: "[ParentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ConversionUnite_Unite",
                schema: "catalog",
                table: "ConversionUnite",
                column: "Unite");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "catalog",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PrixArticle_SocieteId_ArticleId_Type_DebutUtc",
                schema: "catalog",
                table: "PrixArticle",
                columns: new[] { "SocieteId", "ArticleId", "Type", "DebutUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_PrixArticle_EnVigueur",
                schema: "catalog",
                table: "PrixArticle",
                columns: new[] { "ArticleId", "Type" },
                unique: true,
                filter: "[FinUtc] IS NULL");

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("catalog"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("catalog",
                ("Categorie", "SocieteId"), ("Article", "SocieteId"), ("ConversionUnite", "SocieteId"), ("PrixArticle", "SocieteId")));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("catalog"));

            migrationBuilder.DropTable(
                name: "ConversionUnite",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "PrixArticle",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Article",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Categorie",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Unite",
                schema: "catalog");
        }
    }
}
