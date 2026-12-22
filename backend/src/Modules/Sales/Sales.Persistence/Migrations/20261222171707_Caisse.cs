using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Caisse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NombreVentesCredit",
                schema: "sales",
                table: "Client",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Vente",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    VendeurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RemisePourcent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MontantBrutHT = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    RemiseTotale = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    TotalHT = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    TotalTaxe = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    TotalTTC = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    RemiseExigePdg = table.Column<bool>(type: "bit", nullable: false),
                    RemiseValideeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FinaliseeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValideeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    MotifAnnulation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vente", x => x.Id);
                    table.CheckConstraint("CK_Vente_Remise", "[RemiseValideeParId] IS NULL OR [RemiseValideeParId] <> [VendeurId]");
                    table.CheckConstraint("CK_Vente_Statut", "[Statut] IN ('Brouillon','EnAttenteValidation','Validee','Annulee')");
                    table.CheckConstraint("CK_Vente_Totaux", "[TotalTTC] = [TotalHT] + [TotalTaxe] AND [TotalHT] = [MontantBrutHT] - [RemiseTotale] AND [RemiseTotale] >= 0");
                    table.CheckConstraint("CK_Vente_Type", "[Type] IN ('Detail','Gros')");
                    table.ForeignKey(
                        name: "FK_Vente_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EcheanceCredit",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Echeance = table.Column<DateOnly>(type: "date", nullable: false),
                    MontantRegle = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EcheanceCredit", x => x.Id);
                    table.CheckConstraint("CK_EcheanceCredit_Montants", "[Montant] > 0 AND [MontantRegle] >= 0 AND [MontantRegle] <= [Montant]");
                    table.CheckConstraint("CK_EcheanceCredit_Statut", "[Statut] IN ('Ouverte','Reglee')");
                    table.ForeignKey(
                        name: "FK_EcheanceCredit_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "sales",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EcheanceCredit_Vente_VenteId",
                        column: x => x.VenteId,
                        principalSchema: "sales",
                        principalTable: "Vente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LigneVente",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Designation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Unite = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    QuantiteBase = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrixUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TauxTaxe = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MontantBrutHT = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Remise = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    MontantHT = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Taxe = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    CoutUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LigneVente", x => x.Id);
                    table.CheckConstraint("CK_LigneVente_Quantite", "[Quantite] > 0 AND [QuantiteBase] > 0");
                    table.ForeignKey(
                        name: "FK_LigneVente_Vente_VenteId",
                        column: x => x.VenteId,
                        principalSchema: "sales",
                        principalTable: "Vente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReglementVente",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Moyen = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Montant = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    EncaissementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReglementVente", x => x.Id);
                    table.CheckConstraint("CK_ReglementVente_Encaissement", "([Moyen] IN ('Provision','Credit') AND [EncaissementId] IS NULL) OR ([Moyen] NOT IN ('Provision','Credit') AND [EncaissementId] IS NOT NULL)");
                    table.CheckConstraint("CK_ReglementVente_Montant", "[Montant] > 0");
                    table.CheckConstraint("CK_ReglementVente_Moyen", "[Moyen] IN ('Especes','Bankily','Masrvi','Seddad','BIMBANK','Provision','Credit')");
                    table.ForeignKey(
                        name: "FK_ReglementVente_Vente_VenteId",
                        column: x => x.VenteId,
                        principalSchema: "sales",
                        principalTable: "Vente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EcheanceCredit_ClientId",
                schema: "sales",
                table: "EcheanceCredit",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_EcheanceCredit_SocieteId_ClientId_Statut",
                schema: "sales",
                table: "EcheanceCredit",
                columns: new[] { "SocieteId", "ClientId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_EcheanceCredit_VenteId",
                schema: "sales",
                table: "EcheanceCredit",
                column: "VenteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LigneVente_VenteId",
                schema: "sales",
                table: "LigneVente",
                column: "VenteId");

            migrationBuilder.CreateIndex(
                name: "IX_ReglementVente_VenteId",
                schema: "sales",
                table: "ReglementVente",
                column: "VenteId");

            migrationBuilder.CreateIndex(
                name: "UX_ReglementVente_Encaissement",
                schema: "sales",
                table: "ReglementVente",
                column: "EncaissementId",
                unique: true,
                filter: "[EncaissementId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Vente_ClientId",
                schema: "sales",
                table: "Vente",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_Vente_SocieteId_CreeLeUtc",
                schema: "sales",
                table: "Vente",
                columns: new[] { "SocieteId", "CreeLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Vente_SocieteId_Numero",
                schema: "sales",
                table: "Vente",
                columns: new[] { "SocieteId", "Numero" },
                unique: true);

            // RLS : la politique du schéma est recréée avec les nouvelles tables à SocieteId (RM-003).
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("sales"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("sales"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("sales", ("Client", "SocieteId"), ("DerogationCredit", "SocieteId"),
                ("MouvementProvision", "SocieteId"), ("SoldeProvision", "SocieteId"), ("DemandeRemboursementProvision", "SocieteId"),
                ("Vente", "SocieteId"), ("EcheanceCredit", "SocieteId")));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("sales"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("sales"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("sales", ("Client", "SocieteId"), ("DerogationCredit", "SocieteId"),
                ("MouvementProvision", "SocieteId"), ("SoldeProvision", "SocieteId"), ("DemandeRemboursementProvision", "SocieteId")));

            migrationBuilder.DropTable(
                name: "EcheanceCredit",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "LigneVente",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ReglementVente",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "Vente",
                schema: "sales");

            migrationBuilder.DropColumn(
                name: "NombreVentesCredit",
                schema: "sales",
                table: "Client");
        }
    }
}
