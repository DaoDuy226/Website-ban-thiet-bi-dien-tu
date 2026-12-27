using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentPrimaryReconciliationIndependent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                BEGIN TRY
                    IF EXISTS (
                        SELECT 1
                        FROM [Orders] AS o
                        WHERE o.[PaymentMethod] = N'VnPay'
                          AND o.[PaymentStatus] = N'Paid'
                          AND NOT EXISTS (
                              SELECT 1
                              FROM [Payments] AS p
                              WHERE p.[OrderId] = o.[Id]
                                AND p.[Provider] = N'vnpay'
                                AND p.[Status] = N'Succeeded'))
                        THROW 51001, 'VNPay preflight failed: a Paid VNPay Order has no successful VNPay Payment.', 1;

                    IF EXISTS (
                        SELECT 1
                        FROM [Payments] AS p
                        INNER JOIN [Orders] AS o ON o.[Id] = p.[OrderId]
                        WHERE p.[Status] = N'Succeeded'
                          AND (o.[PaymentMethod] <> N'VnPay'
                            OR o.[PaymentStatus] <> N'Paid'
                            OR p.[Provider] <> N'vnpay'
                            OR p.[Amount] <> o.[TotalAmount]))
                        THROW 51002, 'VNPay preflight failed: a successful Payment does not match its Order method, status, provider, or amount.', 1;

                    IF EXISTS (
                        SELECT 1
                        FROM [Payments] AS p
                        LEFT JOIN [Orders] AS o ON o.[Id] = p.[OrderId]
                        WHERE o.[Id] IS NULL)
                        THROW 51005, 'VNPay preflight failed: a Payment references an Order that does not exist.', 1;

                END TRY
                BEGIN CATCH
                    THROW;
                END CATCH;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Payments_OrderId",
                table: "Payments");

            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                table: "Payments",
                type: "bit",
                nullable: true);

            migrationBuilder.Sql(
                "EXEC(N'UPDATE [Payments] SET [IsPrimary] = 0;');");

            migrationBuilder.Sql(
                """
                EXEC(N'
                ;WITH RankedSuccessfulPayments AS
                (
                    SELECT p.[Id],
                        ROW_NUMBER() OVER (
                            PARTITION BY p.[OrderId]
                            ORDER BY
                                CASE WHEN o.[PaidAt] IS NOT NULL AND p.[PaidAt] = o.[PaidAt] THEN 0 ELSE 1 END,
                                CASE WHEN p.[PaidAt] IS NULL THEN 1 ELSE 0 END,
                                p.[PaidAt],
                                p.[CreatedAt],
                                p.[Id]) AS [RankNumber]
                    FROM [Payments] AS p
                    INNER JOIN [Orders] AS o ON o.[Id] = p.[OrderId]
                    WHERE p.[Status] = N''Succeeded''
                )
                UPDATE p
                SET [IsPrimary] = CASE WHEN ranked.[RankNumber] = 1 THEN 1 ELSE 0 END
                FROM [Payments] AS p
                INNER JOIN RankedSuccessfulPayments AS ranked ON ranked.[Id] = p.[Id];
                ');
                """);

            migrationBuilder.Sql(
                "EXEC(N'ALTER TABLE [Payments] ALTER COLUMN [IsPrimary] bit NOT NULL;');");

            migrationBuilder.Sql(
                "EXEC(N'ALTER TABLE [Payments] ADD CONSTRAINT [CK_Payments_PrimaryMustBeSucceeded] CHECK ([IsPrimary] = 0 OR [Status] = N''Succeeded'');');");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Payments_OrderId_Id",
                table: "Payments",
                columns: new[] { "OrderId", "Id" });

            migrationBuilder.Sql(
                "EXEC(N'CREATE UNIQUE INDEX [IX_Payments_OrderId_IsPrimary] ON [Payments] ([OrderId], [IsPrimary]) WHERE [IsPrimary] = 1;');");

            migrationBuilder.CreateTable(
                name: "PaymentReconciliationCases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    DuplicatePaymentId = table.Column<int>(type: "int", nullable: false),
                    PrimaryPaymentId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentReconciliationCases", x => x.Id);
                    table.CheckConstraint("CK_PaymentReconciliationCases_DistinctPayments", "[DuplicatePaymentId] <> [PrimaryPaymentId]");
                    table.ForeignKey(
                        name: "FK_PaymentReconciliationCases_Payments_OrderId_DuplicatePaymentId",
                        columns: x => new { x.OrderId, x.DuplicatePaymentId },
                        principalTable: "Payments",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentReconciliationCases_Payments_OrderId_PrimaryPaymentId",
                        columns: x => new { x.OrderId, x.PrimaryPaymentId },
                        principalTable: "Payments",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationCases_DuplicatePaymentId",
                table: "PaymentReconciliationCases",
                column: "DuplicatePaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationCases_OrderId_DuplicatePaymentId",
                table: "PaymentReconciliationCases",
                columns: new[] { "OrderId", "DuplicatePaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationCases_OrderId_PrimaryPaymentId",
                table: "PaymentReconciliationCases",
                columns: new[] { "OrderId", "PrimaryPaymentId" });

            migrationBuilder.Sql(
                """
                ;WITH RankedSuccessfulPayments AS
                (
                    SELECT p.[Id], p.[OrderId],
                        ROW_NUMBER() OVER (
                            PARTITION BY p.[OrderId]
                            ORDER BY
                                CASE WHEN o.[PaidAt] IS NOT NULL AND p.[PaidAt] = o.[PaidAt] THEN 0 ELSE 1 END,
                                CASE WHEN p.[PaidAt] IS NULL THEN 1 ELSE 0 END,
                                p.[PaidAt],
                                p.[CreatedAt],
                                p.[Id]) AS [RankNumber],
                        FIRST_VALUE(p.[Id]) OVER (
                            PARTITION BY p.[OrderId]
                            ORDER BY
                                CASE WHEN o.[PaidAt] IS NOT NULL AND p.[PaidAt] = o.[PaidAt] THEN 0 ELSE 1 END,
                                CASE WHEN p.[PaidAt] IS NULL THEN 1 ELSE 0 END,
                                p.[PaidAt],
                                p.[CreatedAt],
                                p.[Id]) AS [PrimaryPaymentId]
                    FROM [Payments] AS p
                    INNER JOIN [Orders] AS o ON o.[Id] = p.[OrderId]
                    WHERE p.[Status] = N'Succeeded'
                )
                INSERT INTO [PaymentReconciliationCases]
                    ([OrderId], [DuplicatePaymentId], [PrimaryPaymentId], [Status], [CreatedAt])
                SELECT [OrderId], [Id], [PrimaryPaymentId], N'PendingReview', SYSUTCDATETIME()
                FROM RankedSuccessfulPayments
                WHERE [RankNumber] > 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                BEGIN TRY
                    IF EXISTS (SELECT 1 FROM [PaymentReconciliationCases])
                        THROW 51003, 'Cannot roll back Payment reconciliation while reconciliation cases exist; export or resolve them first.', 1;
                    IF EXISTS (SELECT 1 FROM [Payments] WHERE [IsPrimary] = 1)
                        THROW 51004, 'Cannot roll back Payment primary assignments while primary Payments exist; review the data first.', 1;

                END TRY
                BEGIN CATCH
                    THROW;
                END CATCH;
                """);

            migrationBuilder.DropTable(
                name: "PaymentReconciliationCases");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Payments_OrderId_Id",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_OrderId_IsPrimary",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_PrimaryMustBeSucceeded",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "IsPrimary",
                table: "Payments");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_OrderId",
                table: "Payments",
                column: "OrderId");
        }
    }
}
