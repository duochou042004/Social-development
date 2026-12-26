-- Read-only count for BANNED-LEGACY-ROWS and PENDING-LEGACY-ROWS (F-34, F-35). Run it on the application database.
-- BannedRows:          conversation rows next to a banned member row
-- PendingRows:         conversation rows next to a member row that waits for approval, without a channel subscription
-- OwnersWithoutAccess: owners of a group whose own member row is banned or waits for approval
SELECT
    COUNT(CASE WHEN ug.IsBanned = 1 AND uc.Id IS NOT NULL THEN 1 END) AS BannedRows,
    COUNT(CASE WHEN ug.IsBanned = 0 AND uc.Id IS NOT NULL AND s.Id IS NULL THEN 1 END) AS PendingRows,
    COUNT(CASE WHEN g.OwnerId = ug.UserId AND g.IsDeleted = 0 THEN 1 END) AS OwnersWithoutAccess
FROM UserGroups ug
JOIN Groups g ON g.Id = ug.GroupId
LEFT JOIN UserConversations uc ON uc.UserId = ug.UserId AND uc.ConversationId = g.ConversationId
LEFT JOIN UserChannels s ON s.UserId = ug.UserId AND s.ChannelId = ug.GroupId
WHERE ug.IsBanned = 1 OR ug.IsApproved = 0;
