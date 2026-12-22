using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sales");

            migrationBuilder.CreateTable(
                name: "Client",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Telephone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    PlafondCredit = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    PlafondPropose = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    PlafondProposeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlafondValideParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Bloque = table.Column<bool>(type: "bit", nullable: false),
                    MotifBlocage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BloqueParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BloqueLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Client", x => x.Id);
                    table.CheckConstraint("CK_Client_Plafond", "[PlafondCredit] >= 0 AND ([PlafondPropose] IS NULL OR [PlafondPropose] > [PlafondCredit])");
                    table.CheckConstraint("CK_Client_Type", "[Type] IN ('Particulier','Pro','Revendeur')");
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "sales",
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
                name: "DemandeRemboursementProvision",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExigePdg = table.Column<bool>(type: "bit", nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DemandeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DemandeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DecideParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecideLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    MotifRefus = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MouvementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandeRemboursementProvision", x => x.Id);
                    table.CheckConstraint("CK_DemandeRemboursement_Decideur", "[DecideParId] IS NULL OR [DecideParId] <> [DemandeParId]");
                    table.CheckConstraint("CK_DemandeRemboursement_Montant", "[Montant] > 0");
                    table.CheckConstraint("CK_DemandeRemboursement_Statut", "[Statut] IN ('EnAttente','Validee','Refusee')");
                    table.ForeignKey(
                        name: "FK_DemandeRemboursementProvision_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DerogationCredit",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DemandeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DemandeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DecideParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecideLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ExpireLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UtiliseePar = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DerogationCredit", x => x.Id);
                    table.CheckConstraint("CK_DerogationCredit_Decideur", "[DecideParId] IS NULL OR [DecideParId] <> [DemandeParId]");
                    table.CheckConstraint("CK_DerogationCredit_Montant", "[Montant] > 0");
                    table.CheckConstraint("CK_DerogationCredit_Statut", "[Statut] IN ('EnAttente','Accordee','Refusee','Utilisee')");
                    table.ForeignKey(
                        name: "FK_DerogationCredit_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MouvementProvision",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SoldeApres = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    DocumentReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Motif = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActeurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MouvementProvision", x => x.Id);
                    table.CheckConstraint("CK_MouvementProvision_Signe", "([Type] = 'Depot' AND [Montant] > 0) OR ([Type] <> 'Depot' AND [Montant] < 0)");
                    table.CheckConstraint("CK_MouvementProvision_SoldeApres", "[SoldeApres] >= 0");
                    table.CheckConstraint("CK_MouvementProvision_Type", "[Type] IN ('Depot','Consommation','Remboursement')");
                    table.ForeignKey(
                        name: "FK_MouvementProvision_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SoldeProvision",
                schema: "sales",
                columns: table => new
                {
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Solde = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    DernierMouvementUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoldeProvision", x => new { x.SocieteId, x.ClientId });
                    table.CheckConstraint("CK_SoldeProvision_Positif", "[Solde] >= 0");
                    table.ForeignKey(
                        name: "FK_SoldeProvision_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Client_SocieteId_Code",
                schema: "sales",
                table: "Client",
                columns: new[] { "SocieteId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Client_SocieteId_Nom",
                schema: "sales",
                table: "Client",
                columns: new[] { "SocieteId", "Nom" });

            migrationBuilder.CreateIndex(
                name: "IX_DemandeRemboursementProvision_ClientId",
                schema: "sales",
                table: "DemandeRemboursementProvision",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_DemandeRemboursementProvision_SocieteId_Statut",
                schema: "sales",
                table: "DemandeRemboursementProvision",
                columns: new[] { "SocieteId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_DerogationCredit_ClientId",
                schema: "sales",
                table: "DerogationCredit",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_DerogationCredit_SocieteId_ClientId_Statut",
                schema: "sales",
                table: "DerogationCredit",
                columns: new[] { "SocieteId", "ClientId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_MouvementProvision_ClientId",
                schema: "sales",
                table: "MouvementProvision",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MouvementProvision_SocieteId_ClientId_DateUtc",
                schema: "sales",
                table: "MouvementProvision",
                columns: new[] { "SocieteId", "ClientId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_MouvementProvision_Document",
                schema: "sales",
                table: "MouvementProvision",
                columns: new[] { "SocieteId", "DocumentType", "DocumentReference" },
                unique: true,
                filter: "[Type] IN ('Consommation','Remboursement')");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "sales",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SoldeProvision_ClientId",
                schema: "sales",
                table: "SoldeProvision",
                column: "ClientId");

            // Défense en profondeur RM-003 : Row-Level Security sur les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("sales"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("sales", ("Client", "SocieteId"), ("DerogationCredit", "SocieteId"),
                ("MouvementProvision", "SocieteId"), ("SoldeProvision", "SocieteId"), ("DemandeRemboursementProvision", "SocieteId")));

            // RM-002 / ADR-0003 : le registre des provisions est en ajout seul, même pour du SQL écrit à la main.
            migrationBuilder.Sql("""
                CREATE TRIGGER [sales].[TR_MouvementProvision_AjoutSeul] ON [sales].[MouvementProvision]
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    THROW 51000, N'RM-002 : le registre des provisions est en ajout seul ; corriger par un mouvement inverse validé.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [sales].[TR_MouvementProvision_AjoutSeul];");
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("sales"));

            migrationBuilder.DropTable(
                name: "DemandeRemboursementProvision",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "DerogationCredit",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "MouvementProvision",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "SoldeProvision",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "Client",
                schema: "sales");
        }
    }
}
