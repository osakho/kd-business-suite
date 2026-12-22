using System;
using Microsoft.EntityFrameworkCore.Migrations;
using KdBusiness.Infrastructure.Persistence;

#nullable disable

namespace KdBusiness.Procurement.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "procurement");

            migrationBuilder.CreateTable(
                name: "Fournisseur",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RaisonSociale = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Nif = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Telephone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CoordonneesBancaires = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Statut = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SoumisParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValideParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValideLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fournisseur", x => x.Id);
                    table.CheckConstraint("CK_Fournisseur_Statut", "[Statut] IN ('EnAttenteValidation','Actif','Suspendu')");
                });

            migrationBuilder.CreateTable(
                name: "Outbox",
                schema: "procurement",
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
                name: "BonCommande",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FournisseurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteLivraisonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreeParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ValideParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValideLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    MotifAnnulation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NombreFactures = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BonCommande", x => x.Id);
                    table.CheckConstraint("CK_BonCommande_Statut", "[Statut] IN ('EnAttenteValidation','Valide','PartiellementRecu','Recu','Annule')");
                    table.ForeignKey(
                        name: "FK_BonCommande_Fournisseur_FournisseurId",
                        column: x => x.FournisseurId,
                        principalSchema: "procurement",
                        principalTable: "Fournisseur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FactureFournisseur",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FournisseurId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BonCommandeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NumeroFournisseur = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    DateFacture = table.Column<DateOnly>(type: "date", nullable: false),
                    Devise = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Statut = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Ecarts = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SaisieParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaisieLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    AutoriseParId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AutoriseLeUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FactureFournisseur", x => x.Id);
                    table.CheckConstraint("CK_FactureFournisseur_Statut", "[Statut] IN ('Rapprochee','EnEcart','PaiementAutorise')");
                    table.ForeignKey(
                        name: "FK_FactureFournisseur_BonCommande_BonCommandeId",
                        column: x => x.BonCommandeId,
                        principalSchema: "procurement",
                        principalTable: "BonCommande",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FactureFournisseur_Fournisseur_FournisseurId",
                        column: x => x.FournisseurId,
                        principalSchema: "procurement",
                        principalTable: "Fournisseur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LigneBonCommande",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BonCommandeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Designation = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrixUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    QuantiteRecue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LigneBonCommande", x => x.Id);
                    table.CheckConstraint("CK_LigneBonCommande_Prix", "[PrixUnitaire] >= 0");
                    table.CheckConstraint("CK_LigneBonCommande_Quantites", "[Quantite] > 0 AND [QuantiteRecue] >= 0 AND [QuantiteRecue] <= [Quantite]");
                    table.ForeignKey(
                        name: "FK_LigneBonCommande_BonCommande_BonCommandeId",
                        column: x => x.BonCommandeId,
                        principalSchema: "procurement",
                        principalTable: "BonCommande",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reception",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BonCommandeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RecuParId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reception", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reception_BonCommande_BonCommandeId",
                        column: x => x.BonCommandeId,
                        principalSchema: "procurement",
                        principalTable: "BonCommande",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LigneFacture",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FactureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LigneBonCommandeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrixUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LigneFacture", x => x.Id);
                    table.CheckConstraint("CK_LigneFacture_Valeurs", "[Quantite] > 0 AND [PrixUnitaire] >= 0");
                    table.ForeignKey(
                        name: "FK_LigneFacture_FactureFournisseur_FactureId",
                        column: x => x.FactureId,
                        principalSchema: "procurement",
                        principalTable: "FactureFournisseur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LigneFacture_LigneBonCommande_LigneBonCommandeId",
                        column: x => x.LigneBonCommandeId,
                        principalSchema: "procurement",
                        principalTable: "LigneBonCommande",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LigneReception",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocieteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LigneBonCommandeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantite = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CoutUnitaire = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LigneReception", x => x.Id);
                    table.CheckConstraint("CK_LigneReception_Quantite", "[Quantite] > 0");
                    table.ForeignKey(
                        name: "FK_LigneReception_LigneBonCommande_LigneBonCommandeId",
                        column: x => x.LigneBonCommandeId,
                        principalSchema: "procurement",
                        principalTable: "LigneBonCommande",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LigneReception_Reception_ReceptionId",
                        column: x => x.ReceptionId,
                        principalSchema: "procurement",
                        principalTable: "Reception",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BonCommande_FournisseurId",
                schema: "procurement",
                table: "BonCommande",
                column: "FournisseurId");

            migrationBuilder.CreateIndex(
                name: "IX_BonCommande_SocieteId_Numero",
                schema: "procurement",
                table: "BonCommande",
                columns: new[] { "SocieteId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FactureFournisseur_BonCommandeId",
                schema: "procurement",
                table: "FactureFournisseur",
                column: "BonCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_FactureFournisseur_FournisseurId_NumeroFournisseur",
                schema: "procurement",
                table: "FactureFournisseur",
                columns: new[] { "FournisseurId", "NumeroFournisseur" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fournisseur_SocieteId_Code",
                schema: "procurement",
                table: "Fournisseur",
                columns: new[] { "SocieteId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LigneBonCommande_BonCommandeId",
                schema: "procurement",
                table: "LigneBonCommande",
                column: "BonCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_LigneFacture_FactureId",
                schema: "procurement",
                table: "LigneFacture",
                column: "FactureId");

            migrationBuilder.CreateIndex(
                name: "IX_LigneFacture_LigneBonCommandeId",
                schema: "procurement",
                table: "LigneFacture",
                column: "LigneBonCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_LigneReception_LigneBonCommandeId",
                schema: "procurement",
                table: "LigneReception",
                column: "LigneBonCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_LigneReception_ReceptionId",
                schema: "procurement",
                table: "LigneReception",
                column: "ReceptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_TraiteLeUtc_EnregistreLeUtc",
                schema: "procurement",
                table: "Outbox",
                columns: new[] { "TraiteLeUtc", "EnregistreLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Reception_BonCommandeId",
                schema: "procurement",
                table: "Reception",
                column: "BonCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_Reception_SocieteId_Numero",
                schema: "procurement",
                table: "Reception",
                columns: new[] { "SocieteId", "Numero" },
                unique: true);

            // Défense en profondeur RM-003 : Row-Level Security sur toutes les tables portant SocieteId.
            migrationBuilder.Sql(RowLevelSecurity.CreerPredicat("procurement"));
            migrationBuilder.Sql(RowLevelSecurity.CreerPolitique("procurement",
                ("Fournisseur", "SocieteId"), ("BonCommande", "SocieteId"), ("LigneBonCommande", "SocieteId"), ("Reception", "SocieteId"),
                ("LigneReception", "SocieteId"), ("FactureFournisseur", "SocieteId"), ("LigneFacture", "SocieteId")));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RowLevelSecurity.SupprimerPolitique("procurement"));

            migrationBuilder.DropTable(
                name: "LigneFacture",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "LigneReception",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "Outbox",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "FactureFournisseur",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "LigneBonCommande",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "Reception",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "BonCommande",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "Fournisseur",
                schema: "procurement");
        }
    }
}
