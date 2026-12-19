using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Organization.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "org");

            migrationBuilder.CreateTable(
                name: "Groupe",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Nom = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groupe", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "org",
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
                name: "Societe",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    RaisonSociale = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Nif = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    DeviseParDefaut = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Fuseau = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Actif = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Societe", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Societe_Groupe_GroupeId",
                        column: x => x.GroupeId,
                        principalSchema: "org",
                        principalTable: "Groupe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Site",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Adresse = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Actif = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Site", x => x.Id);
                    table.CheckConstraint("CK_Site_Type", "[Type] IN ('Magasin','Depot','Usine','PointVente')");
                    table.ForeignKey(
                        name: "FK_Site_Societe_SocieteId",
                        column: x => x.SocieteId,
                        principalSchema: "org",
                        principalTable: "Societe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Caisse",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Actif = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Caisse", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Caisse_Site_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "org",
                        principalTable: "Site",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Caisse_SiteId",
                schema: "org",
                table: "Caisse",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_Caisse_SocieteId_Code",
                schema: "org",
                table: "Caisse",
                columns: new[] { "SocieteId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Groupe_Code",
                schema: "org",
                table: "Groupe",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "org",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Site_SocieteId_Nom",
                schema: "org",
                table: "Site",
                columns: new[] { "SocieteId", "Nom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Societe_Code",
                schema: "org",
                table: "Societe",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Societe_GroupeId",
                schema: "org",
                table: "Societe",
                column: "GroupeId");

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("org"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("org", ("Site", "SocieteId"), ("Caisse", "SocieteId")));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("org"));

            migrationBuilder.DropTable(
                name: "Caisse",
                schema: "org");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "org");

            migrationBuilder.DropTable(
                name: "Site",
                schema: "org");

            migrationBuilder.DropTable(
                name: "Societe",
                schema: "org");

            migrationBuilder.DropTable(
                name: "Groupe",
                schema: "org");
        }
    }
}
