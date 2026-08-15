dotnet run    
Building...
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5071
info: Microsoft.Hosting.Lifetime[0]
      Application started. Press Ctrl+C to shut down.
info: Microsoft.Hosting.Lifetime[0]
      Hosting environment: Development
info: Microsoft.Hosting.Lifetime[0]
      Content root path: /home/name/Project/View/src/MessagingApp.Api
warn: Microsoft.AspNetCore.HttpsPolicy.HttpsRedirectionMiddleware[3]
      Failed to determine the https port for redirect.
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (32ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (2ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (12ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__userId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [c].[Id], [c].[CreatedAt], [c].[Type], [t].[Id], [t].[ConversationId], [t].[JoinedAt], [t].[UnreadCount], [t].[UserId], [t].[Id0], [t].[AvatarUrl], [t].[CreatedAt], [t].[DisplayName], [t].[LastSeenAt], [t].[PhoneNumber]
      FROM [UserConversations] AS [u]
      INNER JOIN [Conversations] AS [c] ON [u].[ConversationId] = [c].[Id]
      LEFT JOIN (
          SELECT [u0].[Id], [u0].[ConversationId], [u0].[JoinedAt], [u0].[UnreadCount], [u0].[UserId], [u1].[Id] AS [Id0], [u1].[AvatarUrl], [u1].[CreatedAt], [u1].[DisplayName], [u1].[LastSeenAt], [u1].[PhoneNumber]
          FROM [UserConversations] AS [u0]
          INNER JOIN [Users] AS [u1] ON [u0].[UserId] = [u1].[Id]
      ) AS [t] ON [c].[Id] = [t].[ConversationId]
      WHERE [u].[UserId] = @__userId_0
      ORDER BY [c].[CreatedAt] DESC, [u].[Id], [c].[Id], [t].[Id]
info: MessagingApp.Api.Hubs.ChatHub[0]
      User 5899c07b-10ce-425f-9dbb-08de274cbfdb connected with NEW connectionId 66yGXLW-2qZQDsoCFf7ywA (replaced old: none)
info: MessagingApp.Api.Services.MessageService[0]
      Found 0 pending messages for user 5899c07b-10ce-425f-9dbb-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__userId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [c].[Id], [c].[CreatedAt], [c].[Type], [t].[Id], [t].[ConversationId], [t].[JoinedAt], [t].[UnreadCount], [t].[UserId], [t].[Id0], [t].[AvatarUrl], [t].[CreatedAt], [t].[DisplayName], [t].[LastSeenAt], [t].[PhoneNumber]
      FROM [UserConversations] AS [u]
      INNER JOIN [Conversations] AS [c] ON [u].[ConversationId] = [c].[Id]
      LEFT JOIN (
          SELECT [u0].[Id], [u0].[ConversationId], [u0].[JoinedAt], [u0].[UnreadCount], [u0].[UserId], [u1].[Id] AS [Id0], [u1].[AvatarUrl], [u1].[CreatedAt], [u1].[DisplayName], [u1].[LastSeenAt], [u1].[PhoneNumber]
          FROM [UserConversations] AS [u0]
          INNER JOIN [Users] AS [u1] ON [u0].[UserId] = [u1].[Id]
      ) AS [t] ON [c].[Id] = [t].[ConversationId]
      WHERE [u].[UserId] = @__userId_0
      ORDER BY [c].[CreatedAt] DESC, [u].[Id], [c].[Id], [t].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Hubs.ChatHub[0]
      No unread messages in conversation 1fecff89-20e6-407a-2617-08de274ce9f2 for user 5899c07b-10ce-425f-9dbb-08de274cbfdb
info: MessagingApp.Api.Services.OtpService[0]
      Generated OTP for +84012345678: 419191
info: MessagingApp.Api.Services.OtpService[0]
      SMS: Sending OTP 419191 to +84012345678
info: MessagingApp.Api.Services.OtpService[0]
      OTP validated successfully for +84012345678
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__request_PhoneNumber_0='?' (Size = 20)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[PhoneNumber] = @__request_PhoneNumber_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (12ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Services.AuthService[0]
      User logged in successfully: 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (2ms) [Parameters=[@p0='?' (DbType = Guid), @p1='?' (DbType = DateTime2), @p2='?' (DbType = DateTime2), @p3='?' (DbType = Boolean), @p4='?' (Size = 500), @p5='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      INSERT INTO [RefreshTokens] ([Id], [CreatedAt], [ExpiresAt], [IsRevoked], [Token], [UserId])
      VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__userId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [c].[Id], [c].[CreatedAt], [c].[Type], [t].[Id], [t].[ConversationId], [t].[JoinedAt], [t].[UnreadCount], [t].[UserId], [t].[Id0], [t].[AvatarUrl], [t].[CreatedAt], [t].[DisplayName], [t].[LastSeenAt], [t].[PhoneNumber]
      FROM [UserConversations] AS [u]
      INNER JOIN [Conversations] AS [c] ON [u].[ConversationId] = [c].[Id]
      LEFT JOIN (
          SELECT [u0].[Id], [u0].[ConversationId], [u0].[JoinedAt], [u0].[UnreadCount], [u0].[UserId], [u1].[Id] AS [Id0], [u1].[AvatarUrl], [u1].[CreatedAt], [u1].[DisplayName], [u1].[LastSeenAt], [u1].[PhoneNumber]
          FROM [UserConversations] AS [u0]
          INNER JOIN [Users] AS [u1] ON [u0].[UserId] = [u1].[Id]
      ) AS [t] ON [c].[Id] = [t].[ConversationId]
      WHERE [u].[UserId] = @__userId_0
      ORDER BY [c].[CreatedAt] DESC, [u].[Id], [c].[Id], [t].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__userId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [c].[Id], [c].[CreatedAt], [c].[Type], [t].[Id], [t].[ConversationId], [t].[JoinedAt], [t].[UnreadCount], [t].[UserId], [t].[Id0], [t].[AvatarUrl], [t].[CreatedAt], [t].[DisplayName], [t].[LastSeenAt], [t].[PhoneNumber]
      FROM [UserConversations] AS [u]
      INNER JOIN [Conversations] AS [c] ON [u].[ConversationId] = [c].[Id]
      LEFT JOIN (
          SELECT [u0].[Id], [u0].[ConversationId], [u0].[JoinedAt], [u0].[UnreadCount], [u0].[UserId], [u1].[Id] AS [Id0], [u1].[AvatarUrl], [u1].[CreatedAt], [u1].[DisplayName], [u1].[LastSeenAt], [u1].[PhoneNumber]
          FROM [UserConversations] AS [u0]
          INNER JOIN [Users] AS [u1] ON [u0].[UserId] = [u1].[Id]
      ) AS [t] ON [c].[Id] = [t].[ConversationId]
      WHERE [u].[UserId] = @__userId_0
      ORDER BY [c].[CreatedAt] DESC, [u].[Id], [c].[Id], [t].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (2ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      User 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb connected with NEW connectionId 8dwtRmmggh6gwQZMzUQsNQ (replaced old: none)
info: MessagingApp.Api.Services.MessageService[0]
      Found 0 pending messages for user 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Hubs.ChatHub[0]
      Marking 2 messages as read in conversation 1fecff89-20e6-407a-2617-08de274ce9f2
info: MessagingApp.Api.Services.MessageService[0]
      Message status updated: 69206e05201acdcca4d412e4 to read
info: MessagingApp.Api.Services.MessageService[0]
      Message status updated: 69206e87201acdcca4d412e5 to read
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid), @__userId_1='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId]
      FROM [UserConversations] AS [u]
      WHERE [u].[ConversationId] = @__conversationId_0 AND [u].[UserId] = @__userId_1
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (39ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = Int32)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [UserConversations] SET [UnreadCount] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      Sent ConversationMarkedAsRead to participant 5899c07b-10ce-425f-9dbb-08de274cbfdb, messageIds: 69206e05201acdcca4d412e4, 69206e87201acdcca4d412e5
info: MessagingApp.Api.Hubs.ChatHub[0]
      Conversation 1fecff89-20e6-407a-2617-08de274ce9f2 marked as read by user 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Services.MessageService[0]
      Message created: 69206ee61251bc1c3c6784e7 in conversation 1fecff89-20e6-407a-2617-08de274ce9f2
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Services.MessageService[0]
      Message status updated: 69206ee61251bc1c3c6784e7 to delivered
info: MessagingApp.Api.Hubs.ChatHub[0]
      Marking message 69206ee61251bc1c3c6784e7 as read by user 5899c07b-10ce-425f-9dbb-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid), @__userId_1='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId]
      FROM [UserConversations] AS [u]
      WHERE [u].[ConversationId] = @__conversationId_0 AND [u].[UserId] = @__userId_1
info: MessagingApp.Api.Services.MessageService[0]
      Message status updated: 69206ee61251bc1c3c6784e7 to read
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (0ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Hubs.ChatHub[0]
      Sent read status for message 69206ee61251bc1c3c6784e7 to participant 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (12ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = Int32)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [UserConversations] SET [UnreadCount] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      Message 69206ee61251bc1c3c6784e7 delivered to recipient 5899c07b-10ce-425f-9dbb-08de274cbfdb
info: MessagingApp.Api.Hubs.ChatHub[0]
      Message sent: 69206ee61251bc1c3c6784e7 in conversation 1fecff89-20e6-407a-2617-08de274ce9f2
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (12ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
warn: MessagingApp.Api.Hubs.ChatHub[0]
      ⚠️ NotifyLogout called by User 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb with connectionId 8dwtRmmggh6gwQZMzUQsNQ. Removed from dict: True, RemovedConnectionId: 8dwtRmmggh6gwQZMzUQsNQ
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (2ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      User 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb disconnected
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__refreshToken_0='?' (Size = 500)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [r].[Id], [r].[CreatedAt], [r].[ExpiresAt], [r].[IsRevoked], [r].[Token], [r].[UserId]
      FROM [RefreshTokens] AS [r]
      WHERE [r].[Token] = @__refreshToken_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = Boolean)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [RefreshTokens] SET [IsRevoked] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__get_Item_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[AvatarUrl], [u].[CreatedAt], [u].[DisplayName], [u].[LastSeenAt], [u].[PhoneNumber]
      FROM [Users] AS [u]
      WHERE [u].[Id] = @__get_Item_0
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (2ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = DateTime2)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [Users] SET [LastSeenAt] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      User 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb connected with NEW connectionId 1m7ptFljix-VKNAPJjbhUQ (replaced old: none)
info: MessagingApp.Api.Services.MessageService[0]
      Found 0 pending messages for user 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Services.MessageService[0]
      Message created: 69206f3c1251bc1c3c6784e8 in conversation 1fecff89-20e6-407a-2617-08de274ce9f2
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
info: MessagingApp.Api.Services.MessageService[0]
      Message status updated: 69206f3c1251bc1c3c6784e8 to delivered
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid), @__userId_1='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT TOP(1) [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId]
      FROM [UserConversations] AS [u]
      WHERE [u].[ConversationId] = @__conversationId_0 AND [u].[UserId] = @__userId_1
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (12ms) [Parameters=[@p1='?' (DbType = Guid), @p0='?' (DbType = Int32)], CommandType='Text', CommandTimeout='30']
      SET IMPLICIT_TRANSACTIONS OFF;
      SET NOCOUNT ON;
      UPDATE [UserConversations] SET [UnreadCount] = @p0
      OUTPUT 1
      WHERE [Id] = @p1;
info: MessagingApp.Api.Hubs.ChatHub[0]
      Message 69206f3c1251bc1c3c6784e8 delivered to recipient 06cd5ab7-be9e-4ece-9dbc-08de274cbfdb
info: MessagingApp.Api.Hubs.ChatHub[0]
      Message sent: 69206f3c1251bc1c3c6784e8 in conversation 1fecff89-20e6-407a-2617-08de274ce9f2
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (1ms) [Parameters=[@__conversationId_0='?' (DbType = Guid)], CommandType='Text', CommandTimeout='30']
      SELECT [t].[Id], [t].[CreatedAt], [t].[Type], [t0].[Id], [t0].[ConversationId], [t0].[JoinedAt], [t0].[UnreadCount], [t0].[UserId], [t0].[Id0], [t0].[AvatarUrl], [t0].[CreatedAt], [t0].[DisplayName], [t0].[LastSeenAt], [t0].[PhoneNumber]
      FROM (
          SELECT TOP(1) [c].[Id], [c].[CreatedAt], [c].[Type]
          FROM [Conversations] AS [c]
          WHERE [c].[Id] = @__conversationId_0
      ) AS [t]
      LEFT JOIN (
          SELECT [u].[Id], [u].[ConversationId], [u].[JoinedAt], [u].[UnreadCount], [u].[UserId], [u0].[Id] AS [Id0], [u0].[AvatarUrl], [u0].[CreatedAt], [u0].[DisplayName], [u0].[LastSeenAt], [u0].[PhoneNumber]
          FROM [UserConversations] AS [u]
          INNER JOIN [Users] AS [u0] ON [u].[UserId] = [u0].[Id]
      ) AS [t0] ON [t].[Id] = [t0].[ConversationId]
      ORDER BY [t].[Id], [t0].[Id]
