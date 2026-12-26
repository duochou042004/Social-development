-- Read-only count for BANNED-LEGACY-ROWS and PENDING-LEGACY-ROWS (F-34, F-35). Run it on the application database.
-- The first three numbers are the conversation rows of groups and channels that the API ignores (D-57):
-- BannedRows:          next to a banned member row
-- PendingRows:         next to a member row that waits for approval, without a channel subscription
-- RowsWithoutMember:   without a member row or a subscription (for example a rejected request), or of a deleted group
-- OwnersWithoutAccess: owners of a group whose own member row is banned or waits for approval
SELECT
    COUNT(CASE WHEN ug.IsBanned = 1 THEN 1 END) AS BannedRows,
    COUNT(CASE WHEN ug.IsBanned = 0 AND ug.IsApproved = 0 AND s.Id IS NULL THEN 1 END) AS PendingRows,
    COUNT(CASE WHEN ug.Id IS NULL AND s.Id IS NULL THEN 1 END) AS RowsWithoutMember,
    (SELECT COUNT(*)
     FROM Groups o
     JOIN UserGroups om ON om.GroupId = o.Id AND om.UserId = o.OwnerId
     WHERE o.IsDeleted = 0 AND (om.IsBanned = 1 OR om.IsApproved = 0)) AS OwnersWithoutAccess
FROM UserConversations uc
JOIN Conversations c ON c.Id = uc.ConversationId AND c.Type IN ('Group', 'Channel')
LEFT JOIN Groups g ON g.ConversationId = c.Id AND g.IsDeleted = 0
LEFT JOIN UserGroups ug ON ug.GroupId = g.Id AND ug.UserId = uc.UserId
LEFT JOIN UserChannels s ON s.ChannelId = g.Id AND s.UserId = uc.UserId;
