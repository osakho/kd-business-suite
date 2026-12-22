using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Payments.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "payments");

            migrationBuilder.CreateTable(
                name: "Encaissement",
                schema: "payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Moyen = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DocumentReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TelephonePayeur = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ReferenceExterne = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MotifEchec = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ConfirmeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Encaissement", x => x.Id);
                    table.CheckConstraint("CK_Encaissement_Confirmation", "[Statut] <> 'Confirme' OR ([Source] IS NOT NULL AND [ConfirmeLeUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_Encaissement_Montant", "[Montant] > 0");
                    table.CheckConstraint("CK_Encaissement_Moyen", "[Moyen] IN ('Especes','Bankily','Masrvi','Seddad','BIMBANK','Virement')");
                    table.CheckConstraint("CK_Encaissement_Statut", "[Statut] IN ('EnAttente','Confirme','Echoue')");
                });

            migrationBuilder.CreateTable(
                name: "NotificationPasserelle",
                schema: "payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fournisseur = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IdNotification = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReferenceExterne = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PayloadBrut = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    SignatureValide = table.Column<bool>(type: "bit", nullable: false),
                    RecueLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Resultat = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPasserelle", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "payments",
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

            migrationBuilder.CreateIndex(
                name: "IX_Encaissement_SocieteId_DocumentType_DocumentReference",
                schema: "payments",
                table: "Encaissement",
                columns: new[] { "SocieteId", "DocumentType", "DocumentReference" });

            migrationBuilder.CreateIndex(
                name: "IX_Encaissement_SocieteId_Numero",
                schema: "payments",
                table: "Encaissement",
                columns: new[] { "SocieteId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Encaissement_ReferenceExterne",
                schema: "payments",
                table: "Encaissement",
                columns: new[] { "Moyen", "ReferenceExterne" },
                unique: true,
                filter: "[ReferenceExterne] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationPasserelle_SocieteId_RecueLeUtc",
                schema: "payments",
                table: "NotificationPasserelle",
                columns: new[] { "SocieteId", "RecueLeUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_NotificationPasserelle_Id",
                schema: "payments",
                table: "NotificationPasserelle",
                columns: new[] { "Fournisseur", "IdNotification" },
                unique: true,
                filter: "[SignatureValide] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "payments",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("payments"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("payments", ("Encaissement", "SocieteId"), ("NotificationPasserelle", "SocieteId")));

            // Les notifications reçues sont des preuves : ajout seul (RM-002).
            migrationBuilder.Sql("""
                CREATE TRIGGER [payments].[TR_NotificationPasserelle_AjoutSeul] ON [payments].[NotificationPasserelle]
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    THROW 51000, N'RM-002 : les notifications des fournisseurs de paiement sont conservées telles quelles.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [payments].[TR_NotificationPasserelle_AjoutSeul];");
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("payments"));

            migrationBuilder.DropTable(
                name: "Encaissement",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "NotificationPasserelle",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "payments");
        }
    }
}
