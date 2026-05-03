# Messaging App - Phase 1 MVP

Ứng dụng nhắn tin real-time được xây dựng với .NET Core 8.0, React, SQL Server và MongoDB.

## 🏗️ Kiến trúc

- **Backend**: .NET Core 8.0 Web API + SignalR
- **Frontend**: React 18+
- **Database**: 
  - SQL Server (Users, Conversations, UserConversations)
  - MongoDB (Messages)
- **Authentication**: JWT Bearer Token
- **Real-time**: SignalR WebSocket

## 📋 Yêu cầu hệ thống

- .NET 8.0 SDK
- Docker Desktop
- Node.js 19+ (cho React frontend)
- Visual Studio Code hoặc Visual Studio 2022

## 🚀 Cài đặt và Chạy

### 1. Khởi động Database với Docker

```powershell
# Khởi động SQL Server và MongoDB containers
docker-compose up -d

# Kiểm tra containers đang chạy
docker ps
```

### 2. Áp dụng Database Migrations

```powershell
cd src/MessagingApp.Api

# Tạo migration
dotnet ef migrations add InitialCreate

# Áp dụng migration
dotnet ef database update
```

### 3. Chạy Backend API

```powershell
cd src/MessagingApp.Api
dotnet run
```

API sẽ chạy tại:
- HTTP: http://localhost:5000
- HTTPS: https://localhost:5001
- Swagger UI: https://localhost:5001/swagger

### 4. Test API với Swagger

1. Mở trình duyệt: https://localhost:5001/swagger
2. Test các endpoints:
   - POST /api/auth/send-otp - Gửi OTP
   - POST /api/auth/register - Đăng ký
   - POST /api/auth/login - Đăng nhập

## 📡 API Endpoints

### Authentication
- `POST /api/auth/send-otp` - Gửi OTP đến số điện thoại
- `POST /api/auth/verify-otp` - Xác thực OTP
- `POST /api/auth/register` - Đăng ký tài khoản mới
- `POST /api/auth/login` - Đăng nhập
- `POST /api/auth/refresh-token` - Refresh access token
- `POST /api/auth/logout` - Đăng xuất

### Users
- `GET /api/users/me` - Lấy thông tin user hiện tại
- `PUT /api/users/me` - Cập nhật profile
- `GET /api/users/search?q={query}` - Tìm kiếm users
- `GET /api/users/{id}` - Lấy thông tin user theo ID

### Conversations
- `GET /api/conversations` - Danh sách conversations
- `GET /api/conversations/{id}` - Chi tiết conversation
- `POST /api/conversations` - Tạo conversation mới

### Messages
- `GET /api/messages/{conversationId}?skip=0&limit=50` - Lấy messages

### SignalR Hub
WebSocket endpoint: `wss://localhost:5001/hubs/chat?access_token={jwt_token}`

**Methods:**
- `SendMessage(conversationId, content)` - Gửi tin nhắn
- `TypingIndicator(conversationId, isTyping)` - Typing status
- `MessageRead(messageId, conversationId)` - Đánh dấu đã đọc

**Events:**
- `ReceiveMessage` - Nhận tin nhắn mới
- `MessageSent` - Xác nhận tin nhắn đã gửi
- `UserTyping` - Người khác đang gõ
- `MessageStatusUpdated` - Cập nhật trạng thái tin nhắn

## 🗄️ Database Schema

### SQL Server

**Users**
```sql
- Id (GUID, PK)
- PhoneNumber (string, unique)
- DisplayName (string)
- AvatarUrl (string, nullable)
- CreatedAt (datetime)
- LastSeenAt (datetime, nullable)
```

**Conversations**
```sql
- Id (GUID, PK)
- Type (string: "OneToOne" or "Group")
- CreatedAt (datetime)
```

**UserConversations**
```sql
- Id (GUID, PK)
- UserId (GUID, FK)
- ConversationId (GUID, FK)
- JoinedAt (datetime)
- UnreadCount (int)
```

**RefreshTokens**
```sql
- Id (GUID, PK)
- UserId (GUID, FK)
- Token (string)
- ExpiresAt (datetime)
- CreatedAt (datetime)
- IsRevoked (bool)
```

### MongoDB

**messages collection**
```json
{
  "_id": ObjectId,
  "conversationId": UUID,
  "senderId": UUID,
  "content": string,
  "type": "text" | "image" | "voice",
  "status": "sent" | "delivered" | "read",
  "createdAt": DateTime,
  "readAt": DateTime (nullable)
}
```

**Indexes:**
- conversationId + createdAt (descending)
- senderId
- status

## 🔐 Authentication Flow

1. User gửi số điện thoại → `POST /api/auth/send-otp`
2. Hệ thống gửi OTP 6 số (mock, log trong console)
3. User nhập OTP → `POST /api/auth/register` hoặc `/login`
4. Nhận JWT access token + refresh token
5. Sử dụng Bearer token cho các requests tiếp theo
6. SignalR connection với query param: `?access_token={jwt}`

## 📝 Cấu hình

File `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "SqlServerConnection": "Server=localhost,1433;Database=MessagingDb;User Id=sa;Password=YourStrong@Password123;TrustServerCertificate=True;",
    "MongoDbConnection": "mongodb://admin:YourStrong@Password123@localhost:27017"
  },
  "MongoDbSettings": {
    "DatabaseName": "messaging",
    "MessagesCollectionName": "messages"
  },
  "JwtSettings": {
    "Secret": "YourSuperSecretKeyForJwtTokenGeneration123456789",
    "Issuer": "MessagingApp",
    "Audience": "MessagingAppUsers",
    "ExpiryMinutes": 60,
    "RefreshTokenExpiryDays": 7
  }
}
```

## 🧪 Testing

### Test với Swagger UI

1. Gửi OTP: POST /api/auth/send-otp
   ```json
   {
     "phoneNumber": "+84901234567"
   }
   ```
   Response sẽ có OTP (trong development mode)

2. Đăng ký: POST /api/auth/register
   ```json
   {
     "phoneNumber": "+84901234567",
     "otp": "123456",
     "displayName": "Nguyễn Văn A"
   }
   ```

3. Copy access_token từ response
4. Click "Authorize" button, nhập: `Bearer {access_token}`
5. Test các endpoints khác

### Test SignalR (sử dụng tool như SignalR Client)

```javascript
const connection = new signalR.HubConnectionBuilder()
    .withUrl("https://localhost:5001/hubs/chat?access_token=" + accessToken)
    .build();

connection.on("ReceiveMessage", (message) => {
    console.log("New message:", message);
});

await connection.start();
await connection.invoke("SendMessage", {
    conversationId: "guid-here",
    content: "Hello!"
});
```

## 🐛 Troubleshooting

### Docker không khởi động được
```powershell
# Kiểm tra logs
docker-compose logs

# Xóa và tạo lại containers
docker-compose down -v
docker-compose up -d
```

### SQL Server connection failed
- Đợi 30 giây sau khi khởi động container
- Kiểm tra container: `docker ps`
- Kiểm tra logs: `docker logs messaging-sqlserver`

### MongoDB connection failed
- Kiểm tra container: `docker ps`
- Test connection: `docker exec -it messaging-mongodb mongosh -u admin -p YourStrong@Password123`

## 📚 Tài liệu bổ sung

- [Tài liệu Phase 1 đầy đủ](./docs/messaging-mvp-doc.md)
- API Documentation: https://localhost:5001/swagger



## 👥 Team

Backend Developer: [Your Name]

## 📄 License

MIT
