# Tài liệu Giai đoạn 1: MVP - Nền tảng Nhắn tin Cơ bản

## 📋 Tổng quan

**Mục tiêu:** Xây dựng sản phẩm tối thiểu có thể hoạt động - Chat 1-1 real-time với xác thực người dùng cơ bản

**Thời gian dự kiến:** 2-3 tháng

**Tech Stack:**
- Backend: .NET Core 8.0 (Web API + SignalR)
- Frontend Web: React 19+
- Mobile: React Native
- Database: SQL Server (User data) + MongoDB (Messages)
- Real-time: SignalR

---

## 🎯 Requirements Breakdown theo C-A-R

### C - Component (Thành phần hệ thống)
### A - Action (Hành động/Chức năng)
### R - Result (Kết quả mong đợi)

---

## 1️⃣ Module: Xác thực & Quản lý Người dùng

### REQ-AUTH-001: Đăng ký tài khoản
**C:** Authentication Service (Backend) + Registration UI (Web/Mobile)

**A:** 
- Người dùng nhập số điện thoại
- Hệ thống gửi OTP qua SMS
- Người dùng nhập OTP để xác thực
- Người dùng tạo profile (tên hiển thị, avatar tùy chọn)

**R:** 
- Tài khoản được tạo thành công trong SQL Server
- JWT token được cấp phát
- Người dùng được chuyển đến màn hình chính

---

### REQ-AUTH-002: Đăng nhập
**C:** Authentication Service + Login UI

**A:**
- Người dùng nhập số điện thoại
- Hệ thống gửi OTP
- Người dùng nhập OTP
- Hệ thống xác thực

**R:**
- JWT token được cấp phát
- Session được tạo
- Người dùng truy cập được vào app

---

### REQ-AUTH-003: Quản lý phiên đăng nhập
**C:** JWT Middleware + Token Refresh Service

**A:**
- Token tự động refresh trước khi hết hạn
- Xử lý token expired
- Logout và revoke token

**R:**
- Người dùng duy trì trạng thái đăng nhập
- Bảo mật session được đảm bảo

---

### REQ-USER-001: Profile cơ bản
**C:** User Service + Profile UI

**A:**
- Xem profile cá nhân
- Chỉnh sửa tên hiển thị
- Upload/thay đổi avatar
- Xem profile người khác

**R:**
- Thông tin profile được lưu vào SQL Server
- Avatar được lưu vào blob storage
- UI hiển thị đầy đủ thông tin

---

## 2️⃣ Module: Nhắn tin 1-1 Real-time

### REQ-MSG-001: Gửi tin nhắn văn bản
**C:** Message Service (Backend) + Chat UI (Web/Mobile) + SignalR Hub

**A:**
- Người dùng nhập tin nhắn trong ô chat
- Nhấn gửi hoặc Enter
- Tin nhắn được gửi qua SignalR
- Backend lưu vào MongoDB
- Tin nhắn được push real-time đến người nhận

**R:**
- Tin nhắn hiển thị ngay lập tức ở cả 2 phía
- Thời gian gửi được ghi nhận
- Message ID được tạo

---

### REQ-MSG-002: Nhận tin nhắn real-time
**C:** SignalR Client + Message Listener + Chat UI

**A:**
- SignalR connection được duy trì liên tục
- Khi có tin nhắn mới, SignalR push đến client
- UI tự động cập nhật danh sách tin nhắn
- Hiển thị notification nếu đang ở màn hình khác

**R:**
- Tin nhắn xuất hiện trong vòng < 1 giây
- Không cần refresh trang
- Trải nghiệm mượt mà

---

### REQ-MSG-003: Trạng thái tin nhắn
**C:** Message Status Service + Status UI Indicator

**A:**
- Khi gửi tin nhắn: hiển thị icon "đang gửi" (clock)
- Khi server nhận: cập nhật "đã gửi" (1 tick)
- Khi người nhận nhận được: "đã nhận" (2 ticks)
- Khi người nhận xem: "đã xem" (2 ticks xanh)

**R:**
- Người gửi biết được trạng thái tin nhắn của mình
- Status được lưu trong MongoDB
- UI cập nhật real-time qua SignalR

---

### REQ-MSG-004: Typing Indicator
**C:** Typing Service + SignalR Hub + Typing UI

**A:**
- Khi người dùng gõ, gửi event "typing" qua SignalR
- Người nhận thấy "... đang nhập"
- Sau 3 giây không gõ, tự động clear indicator

**R:**
- Trải nghiệm tương tác tự nhiên hơn
- Bandwidth tiêu thụ tối thiểu (throttle events)

---

### REQ-MSG-005: Lịch sử tin nhắn
**C:** Message Repository + Chat History UI

**A:**
- Load 50 tin nhắn gần nhất khi mở cuộc trò chuyện
- Scroll lên để load thêm (pagination)
- Hiển thị theo thứ tự thời gian
- Phân cách theo ngày

**R:**
- Lịch sử tin nhắn được lưu trữ trong MongoDB
- Load nhanh với indexing phù hợp
- Infinite scroll mượt mà

---

## 3️⃣ Module: Danh sách Cuộc trò chuyện

### REQ-CONV-001: Danh sách conversations
**C:** Conversation Service + Conversation List UI

**A:**
- Hiển thị danh sách người dùng đã chat
- Sắp xếp theo tin nhắn mới nhất
- Hiển thị: avatar, tên, tin nhắn cuối, thời gian
- Badge số tin nhắn chưa đọc

**R:**
- UI giống Messenger/Telegram
- Cập nhật real-time khi có tin nhắn mới
- Dữ liệu được cache để load nhanh

---

### REQ-CONV-002: Tìm kiếm người dùng
**C:** User Search Service + Search UI

**A:**
- Người dùng nhập số điện thoại hoặc tên
- Hệ thống tìm kiếm trong database
- Hiển thị kết quả
- Chọn để bắt đầu chat

**R:**
- Tìm kiếm nhanh với SQL Server full-text search
- Có thể bắt đầu cuộc trò chuyện mới

---

### REQ-CONV-003: Bắt đầu cuộc trò chuyện mới
**C:** Conversation Create Service + New Chat UI

**A:**
- Chọn người dùng từ kết quả tìm kiếm
- Hệ thống tạo conversation record
- Chuyển đến màn hình chat

**R:**
- Conversation được tạo trong SQL Server
- Mở màn hình chat sẵn sàng nhắn tin

---

## 4️⃣ Module: Hạ tầng Backend Core

### REQ-INFRA-001: SignalR Hub Setup
**C:** SignalR Hub + Connection Manager

**A:**
- Thiết lập SignalR Hub cho real-time messaging
- Quản lý connections (mapping userId với connectionId)
- Handle connect/disconnect events
- Implement reconnection logic

**R:**
- Kết nối real-time ổn định
- Auto-reconnect khi mất kết nối
- Scalable cho nhiều concurrent users

---

### REQ-INFRA-002: API Gateway
**C:** .NET Core Web API + Routing

**A:**
- RESTful API cho các thao tác CRUD
- JWT authentication middleware
- Rate limiting
- Request/Response logging

**R:**
- API endpoints rõ ràng và consistent
- Bảo mật tốt
- Dễ dàng debug và monitor

---

### REQ-INFRA-003: Database Schema
**C:** SQL Server + MongoDB Schema

**A:**
- SQL Server: Users, Conversations, UserConversations
- MongoDB: Messages collection với indexing
- Migration scripts
- Seed data cho testing

**R:**
- Schema được thiết kế tối ưu
- Query performance tốt
- Dễ dàng scale

---

## 5️⃣ Module: Frontend Core

### REQ-FE-001: WebSocket Connection Management
**C:** SignalR Client Wrapper + Connection State Manager

**A:**
- Tự động kết nối khi app khởi động
- Xử lý reconnection
- Queue messages khi offline
- Hiển thị connection status

**R:**
- Kết nối luôn được duy trì
- UX tốt ngay cả khi có vấn đề network

---

### REQ-FE-002: State Management
**C:** Redux/Context API + Store Structure

**A:**
- Quản lý auth state
- Quản lý conversations list
- Quản lý messages cho mỗi conversation
- Sync state với backend

**R:**
- State consistent giữa các components
- Performance tốt
- Dễ debug

---

### REQ-FE-003: Responsive UI
**C:** React Components + CSS/Styled Components

**A:**
- Thiết kế layout responsive (mobile-first)
- Chat UI với message bubbles
- Conversation list với avatars
- Loading states và error handling

**R:**
- UI đẹp, hiện đại
- Hoạt động tốt trên mọi màn hình
- Smooth animations

---

## 📊 Task Mapping & Priority

### 🔴 Priority 1 - Foundation (Tuần 1-3)
**Tasks:**
1. Setup projects (.NET Core API, React Web, React Native)
2. Configure SQL Server + MongoDB
3. Implement User Registration/Login (REQ-AUTH-001, 002, 003)
4. Basic Profile Management (REQ-USER-001)
5. JWT Authentication middleware
6. Setup SignalR Hub (REQ-INFRA-001)

**Deliverable:** Có thể đăng ký, đăng nhập, xem profile

---

### 🟠 Priority 2 - Core Messaging (Tuần 4-7)
**Tasks:**
1. Implement Message Service (REQ-MSG-001)
2. SignalR real-time messaging (REQ-MSG-002)
3. Message status tracking (REQ-MSG-003)
4. Chat UI components (Web + Mobile)
5. Message persistence in MongoDB
6. Typing indicator (REQ-MSG-004)

**Deliverable:** Có thể chat 1-1 real-time với message status

---

### 🟡 Priority 3 - Conversation Management (Tuần 8-10)
**Tasks:**
1. Conversation list UI (REQ-CONV-001)
2. User search (REQ-CONV-002)
3. Create new conversation (REQ-CONV-003)
4. Message history with pagination (REQ-MSG-005)
5. Unread message counter
6. Last message preview

**Deliverable:** Quản lý nhiều cuộc trò chuyện, xem lịch sử

---

### 🟢 Priority 4 - Polish & Testing (Tuần 11-12)
**Tasks:**
1. Error handling và validation
2. Loading states và optimistic UI
3. Push notifications (basic)
4. Performance optimization
5. Unit tests cho critical paths
6. Integration testing
7. Bug fixes

**Deliverable:** App stable, ready for beta testing

---

## 🗄️ Database Design Summary

### SQL Server - Users & Conversations
```
Users: Id, PhoneNumber, DisplayName, AvatarUrl, CreatedAt, LastSeenAt
Conversations: Id, Type (1-1/Group), CreatedAt
UserConversations: UserId, ConversationId, JoinedAt, UnreadCount
```

### MongoDB - Messages
```
Messages: {
  _id, 
  conversationId, 
  senderId, 
  content, 
  type (text/image/voice),
  status (sent/delivered/read),
  createdAt,
  readAt
}
Index: conversationId + createdAt
```

---

## 🔗 API Endpoints Overview

### Authentication
- POST /api/auth/register - Đăng ký
- POST /api/auth/send-otp - Gửi OTP
- POST /api/auth/verify-otp - Xác thực OTP
- POST /api/auth/login - Đăng nhập
- POST /api/auth/refresh-token - Refresh token

### Users
- GET /api/users/me - Profile hiện tại
- PUT /api/users/me - Cập nhật profile
- POST /api/users/avatar - Upload avatar
- GET /api/users/search?q={query} - Tìm kiếm user

### Conversations
- GET /api/conversations - Danh sách conversations
- POST /api/conversations - Tạo conversation mới
- GET /api/conversations/{id} - Chi tiết conversation

### Messages
- GET /api/messages/{conversationId} - Lấy messages (có pagination)
- POST /api/messages - Gửi message (REST fallback)

### SignalR Hub
- SendMessage(conversationId, content) - Gửi tin nhắn
- TypingIndicator(conversationId, isTyping) - Typing status
- MessageDelivered(messageId) - Cập nhật delivered
- MessageRead(messageId) - Cập nhật read

---

## ✅ Definition of Done cho MVP

Giai đoạn 1 được coi là hoàn thành khi:

1. ✅ Người dùng có thể đăng ký/đăng nhập bằng số điện thoại + OTP
2. ✅ Có thể tìm kiếm người dùng khác bằng SĐT
3. ✅ Có thể gửi/nhận tin nhắn văn bản real-time (< 1s latency)
4. ✅ Tin nhắn có đầy đủ status: sent/delivered/read
5. ✅ Typing indicator hoạt động
6. ✅ Danh sách conversations cập nhật real-time
7. ✅ Có thể xem lịch sử tin nhắn với pagination
8. ✅ UI responsive trên cả Web và Mobile
9. ✅ Không có critical bugs
10. ✅ Performance: Load < 2s, message delivery < 1s

---

## 🚀 Next Steps

Sau khi hoàn thành Giai đoạn 1:
- Beta testing với nhóm nhỏ (10-20 users)
- Thu thập feedback
- Fix bugs và tối ưu performance
- Chuẩn bị cho Giai đoạn 2: Media messaging & reactions
