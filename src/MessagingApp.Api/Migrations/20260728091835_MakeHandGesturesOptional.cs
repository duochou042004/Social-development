using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MessagingApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class MakeHandGesturesOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing users already had this pack through IsDefault. Preserve
            // that experience with an explicit membership before making it an
            // optional catalog pack for new users.
            migrationBuilder.Sql(
                """
                INSERT INTO [UserStickerPacks]
                    ([UserId], [StickerPackId], [Order], [AddedAt])
                SELECT
                    [u].[Id],
                    [sp].[Id],
                    COALESCE(
                        (
                            SELECT MAX([existing].[Order])
                            FROM [UserStickerPacks] AS [existing]
                            WHERE [existing].[UserId] = [u].[Id]
                        ),
                        -1
                    ) + CAST(
                        ROW_NUMBER() OVER (
                            PARTITION BY [u].[Id]
                            ORDER BY [sp].[CreatedAt], [sp].[Id]
                        ) AS int
                    ),
                    SYSUTCDATETIME()
                FROM [Users] AS [u]
                CROSS JOIN [StickerPacks] AS [sp]
                WHERE [sp].[Name] = N'Hand Gestures'
                    AND [sp].[IsDefault] = CAST(1 AS bit)
                    AND NOT EXISTS (
                        SELECT 1
                        FROM [UserStickerPacks] AS [membership]
                        WHERE [membership].[UserId] = [u].[Id]
                            AND [membership].[StickerPackId] = [sp].[Id]
                    );

                UPDATE [StickerPacks]
                SET [IsDefault] = CAST(0 AS bit)
                WHERE [Name] = N'Hand Gestures'
                    AND [IsDefault] = CAST(1 AS bit);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Membership rows are intentionally retained: removing them here
            // could discard user choices made while the migration was active.
            migrationBuilder.Sql(
                """
                UPDATE [StickerPacks]
                SET [IsDefault] = CAST(1 AS bit)
                WHERE [Name] = N'Hand Gestures';
                """);
        }
    }
}
