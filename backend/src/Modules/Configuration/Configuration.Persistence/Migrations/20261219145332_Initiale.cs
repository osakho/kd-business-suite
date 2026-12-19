using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Configuration.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "config");

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "config",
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
                name: "Parametre",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Valeur = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parametre", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RequeteIdempotente",
                schema: "config",
                columns: table => new
                {
                    Cle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UtilisateurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Empreinte = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReponseStatut = table.Column<int>(type: "int", nullable: true),
                    ReponseCorps = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpireLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequeteIdempotente", x => new { x.Cle, x.UtilisateurId });
                });

            migrationBuilder.CreateTable(
                name: "SequenceDocument",
                schema: "config",
                columns: table => new
                {
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeDocument = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Exercice = table.Column<int>(type: "int", nullable: false),
                    Prochain = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SequenceDocument", x => new { x.SocieteId, x.TypeDocument, x.Exercice });
                    table.CheckConstraint("CK_SequenceDocument_Prochain", "[Prochain] >= 1");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "config",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Parametre_SocieteId_Cle",
                schema: "config",
                table: "Parametre",
                columns: new[] { "SocieteId", "Cle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RequeteIdempotente_ExpireLeUtc",
                schema: "config",
                table: "RequeteIdempotente",
                column: "ExpireLeUtc");

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("config"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("config", ("Parametre", "SocieteId"), ("SequenceDocument", "SocieteId")));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("config"));

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "config");

            migrationBuilder.DropTable(
                name: "Parametre",
                schema: "config");

            migrationBuilder.DropTable(
                name: "RequeteIdempotente",
                schema: "config");

            migrationBuilder.DropTable(
                name: "SequenceDocument",
                schema: "config");
        }
    }
}
