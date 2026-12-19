using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KdBusiness.Infrastructure.Audit.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "JournalAudit",
                schema: "audit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Numero = table.Column<long>(type: "bigint", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DateServeurUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UtilisateurId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Entite = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EntiteId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AnciennesValeurs = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NouvellesValeurs = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AdresseIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    HashPrecedent = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalAudit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JournalAudit_Entite_EntiteId",
                schema: "audit",
                table: "JournalAudit",
                columns: new[] { "Entite", "EntiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalAudit_Numero",
                schema: "audit",
                table: "JournalAudit",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalAudit_SocieteId_DateServeurUtc",
                schema: "audit",
                table: "JournalAudit",
                columns: new[] { "SocieteId", "DateServeurUtc" });

            // RM-704 : ajout seul, même pour un compte qui aurait reçu UPDATE/DELETE par erreur.
            // (Un DBA peut désactiver le trigger : c'est alors le chaînage par hachage qui détecte l'altération.)
            migrationBuilder.Sql("""
                CREATE TRIGGER [audit].[TR_JournalAudit_AjoutSeul] ON [audit].[JournalAudit]
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    THROW 51000, N'RM-704 : le journal d''audit est en ajout seul.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [audit].[TR_JournalAudit_AjoutSeul];");

            migrationBuilder.DropTable(
                name: "JournalAudit",
                schema: "audit");
        }
    }
}
