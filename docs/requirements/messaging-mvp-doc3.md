# Tài liệu Giai đoạn 3: Nhắn tin Nhóm & Kênh (Group Chat & Channels)

## 📋 Tổng quan

**Mục tiêu:** Xây dựng hệ thống chat nhóm mạnh mẽ với phân quyền quản trị chi tiết, đồng thời ra mắt tính năng Channels cho phát sóng nội dung một chiều

**Thời gian dự kiến:** 2-3 tháng

**Tech Stack (kế thừa & bổ sung):**
- Backend: .NET Core 8.0 (Web API + SignalR)
- Frontend Web: React 19+
- Mobile: React Native
- Database: SQL Server + MongoDB
- Storage: Azure Blob / AWS S3 (đã có từ GĐ2)
- **Thêm mới:** Redis (Pub/Sub cho scalable group messaging)

**Điều kiện tiên quyết:**
- Giai đoạn 1 & 2 ổn định
- 1-1 messaging hoạt động hoàn hảo
- Media pipeline đã được tối ưu

---

## 🎯 Requirements Breakdown theo C-A-R

---

## 1️⃣ Module: Tạo & Quản lý Nhóm

### REQ-GRP-001: Tạo nhóm mới
**C:** Group Service (Backend) + Create Group UI (Web/Mobile)

**A:**
- Người dùng nhấn "Tạo nhóm mới"
- Nhập tên nhóm (bắt buộc), mô tả (tùy chọn)
- Upload ảnh đại diện nhóm
- Chọn thành viên ban đầu từ danh bạ/danh sách bạn bè
- Xác nhận tạo nhóm

**R:**
- Group record được tạo trong SQL Server
- Người tạo tự động là Owner
- Thành viên được thêm vào UserGroups
- Conversation nhóm được khởi tạo trong MongoDB
- Tất cả thành viên nhận notification được thêm vào nhóm

---

### REQ-GRP-002: Chỉnh sửa thông tin nhóm
**C:** Group Management Service + Group Info UI

**A:**
- Admin/Owner vào phần "Thông tin nhóm"
- Chỉnh sửa tên nhóm
- Thay ảnh đại diện nhóm
- Cập nhật mô tả nhóm
- Thay đổi được broadcast đến tất cả thành viên qua SignalR

**R:**
- Thông tin nhóm cập nhật real-time ở tất cả clients
- Lưu vào SQL Server
- Hiển thị system message "Admin đã đổi tên nhóm thành..."

---

### REQ-GRP-003: Thêm thành viên vào nhóm
**C:** Member Management Service + Add Member UI

**A:**
- Admin tìm kiếm user bằng tên/SĐT/username
- Chọn một hoặc nhiều người để thêm
- Hệ thống kiểm tra user chưa trong nhóm
- Gửi notification đến user được thêm
- Broadcast system message trong nhóm

**R:**
- User mới thấy toàn bộ lịch sử nhóm (configurable)
- Hiển thị system message "Admin đã thêm [tên]..."
- UserGroups record được tạo trong SQL Server

---

### REQ-GRP-004: Rời nhóm & Xóa thành viên
**C:** Member Management Service + Confirmation UI

**A:**
- **Tự rời nhóm:** User vào settings, chọn "Rời nhóm", xác nhận
- **Kick thành viên (Admin):** Chọn member, nhấn "Xóa khỏi nhóm", xác nhận
- Nếu Owner rời nhóm: bắt buộc chuyển quyền Owner hoặc xóa nhóm
- Broadcast system message đến nhóm

**R:**
- UserGroups record bị xóa/deactivate
- User bị kick không thể xem tin nhắn mới
- Hiển thị system message "X đã rời nhóm" / "Admin đã xóa X"

---

### REQ-GRP-005: Link tham gia nhóm (Invite Link)
**C:** Invite Link Service + Share UI

**A:**
- Admin tạo invite link dạng `app.com/join/abc123`
- Tùy chọn thời hạn link (1 giờ / 1 ngày / 7 ngày / không giới hạn)
- Tùy chọn giới hạn số người dùng link
- Revoke (hủy) link bất kỳ lúc nào
- User nhấn link → xem preview nhóm → chọn tham gia

**R:**
- Link được lưu trong SQL Server với metadata
- Kiểm tra điều kiện hợp lệ trước khi cho join
- Sau khi join, user vào nhóm ngay lập tức

---

### REQ-GRP-006: Giải tán nhóm
**C:** Group Delete Service + Confirmation UI

**A:**
- Chỉ Owner mới có quyền giải tán nhóm
- Hiển thị cảnh báo rõ ràng trước khi xóa
- Gửi notification đến tất cả thành viên
- Xóa toàn bộ data liên quan

**R:**
- Nhóm bị xóa hoàn toàn
- Tất cả thành viên nhận thông báo nhóm đã giải tán
- Data có thể soft-delete để audit nếu cần

---

## 2️⃣ Module: Phân quyền & Quản trị Nhóm

### REQ-PERM-001: Hệ thống phân quyền 3 cấp
**C:** Permission Service + Role Manager

**A:**
- **Owner:** Toàn quyền, không thể bị kick, chuyển quyền cho người khác
- **Admin:** Quản lý thành viên, ghim tin, xóa tin, cấm thành viên
- **Member:** Chỉ nhắn tin và xem thông tin cơ bản
- Owner promote/demote thành viên lên/xuống Admin
- Admin không thể kick Admin khác, chỉ Owner mới có quyền này

**R:**
- Role được lưu trong UserGroups (SQL Server)
- Mỗi action được kiểm tra permission trước khi thực thi
- UI ẩn/hiện các tùy chọn theo role của user hiện tại

---

### REQ-PERM-002: Cấm thành viên (Mute & Ban)
**C:** Moderation Service + Moderation UI

**A:**
- **Mute:** Admin tắt quyền nhắn tin của thành viên, có thể đặt thời hạn (1h / 24h / vĩnh viễn)
- **Ban:** Admin xóa thành viên và chặn không cho tham gia lại qua invite link
- Muted/Banned user nhận notification lý do
- Admin xem danh sách banned users và unban

**R:**
- Trạng thái mute/ban lưu trong SQL Server
- Middleware kiểm tra trước mỗi lần gửi tin
- Hiển thị thông báo phù hợp cho user bị hạn chế

---

### REQ-PERM-003: Ghim tin nhắn (Pin Message)
**C:** Pin Service + Pinned Messages UI

**A:**
- Admin long-press message → chọn "Ghim"
- Xác nhận ghim
- Tin ghim hiển thị ở banner phía trên chat
- Tap banner để scroll đến tin được ghim
- Có thể ghim nhiều tin, xem danh sách tất cả tin đã ghim
- Admin có thể bỏ ghim

**R:**
- Pinned messages được lưu trong SQL Server
- Broadcast pin event đến tất cả thành viên
- Hiển thị system message "Admin đã ghim một tin nhắn"

---

### REQ-PERM-004: Cài đặt nhóm nâng cao
**C:** Group Settings Service + Settings UI

**A:**
- Ai có thể gửi tin nhắn (All members / Only admins)
- Ai có thể thêm thành viên (All members / Only admins)
- Ai có thể thay đổi thông tin nhóm (All members / Only admins)
- Bật/tắt tính năng approve khi có người muốn join qua link

**R:**
- Settings được lưu trong SQL Server
- Middleware enforce settings trước mỗi action
- UI phản ánh permissions hiện tại

---

## 3️⃣ Module: Trải nghiệm Chat Nhóm

### REQ-GCHAT-001: Hiển thị tin nhắn nhóm
**C:** Group Message UI + Sender Info Component

**A:**
- Hiển thị avatar và tên người gửi trên mỗi tin nhắn (khác chat 1-1)
- Tap vào avatar/tên để xem profile
- Group tin nhắn liên tiếp từ cùng người gửi (không lặp avatar)
- Hiển thị system messages khác biệt (join/leave/pin)

**R:**
- UI rõ ràng, dễ biết ai đang nói
- System messages có style riêng biệt, centered

---

### REQ-GCHAT-002: @Mention
**C:** Mention Service + Mention UI + Notification

**A:**
- Gõ `@` trong input để hiển thị danh sách thành viên
- Filter danh sách theo text tiếp theo
- Chọn để tag, hiển thị highlight màu trong message
- `@all` để tag toàn bộ thành viên
- Người được mention nhận notification riêng dù đã mute nhóm

**R:**
- Mention được lưu trong metadata của message
- Highlight mention trong chat bubble
- Badge thông báo riêng cho mentions

---

### REQ-GCHAT-003: Read receipts trong nhóm
**C:** Group Read Service + Read Indicator UI

**A:**
- Mỗi message track ai đã xem
- Hiển thị số người đã xem (VD: "Đã xem: 5")
- Tap vào để xem danh sách chi tiết ai đã xem, ai chưa
- Chỉ hiện thị với người gửi và Admin

**R:**
- Read data lưu trong MongoDB (messageId → [userId])
- Không ảnh hưởng performance nhờ batch updates
- UI nhẹ, không gây distraction

---

### REQ-GCHAT-004: Tìm kiếm trong nhóm
**C:** Group Search Service + Search UI

**A:**
- Search theo nội dung tin nhắn trong nhóm
- Filter theo thành viên (xem tin của người cụ thể)
- Filter theo loại media (chỉ xem ảnh, video, file)
- Scroll đến kết quả khi chọn

**R:**
- Full-text search với MongoDB text index
- Media filter query nhanh
- Kết quả có context xung quanh

---

### REQ-GCHAT-005: Danh sách thành viên nhóm
**C:** Member List UI + Member Service

**A:**
- Xem danh sách tất cả thành viên
- Hiển thị role (Owner / Admin / Member)
- Tìm kiếm thành viên
- Xem online status
- Tap vào thành viên: xem profile, nhắn tin riêng, thêm bạn

**R:**
- Danh sách load nhanh với pagination
- Online status real-time qua SignalR
- Actions context-sensitive theo role

---

## 4️⃣ Module: Channels (Kênh phát sóng)

### REQ-CHAN-001: Tạo Channel
**C:** Channel Service + Create Channel UI

**A:**
- Người dùng tạo channel với tên, mô tả, ảnh đại diện
- Chọn loại: Public (ai cũng tìm được) hoặc Private (chỉ qua link)
- Channel name phải unique
- Owner tự động là admin đầu tiên

**R:**
- Channel record trong SQL Server
- Channel xuất hiện trong mục "Khám phá" nếu là Public
- Owner có thể mời Admin cùng quản lý

---

### REQ-CHAN-002: Theo dõi & Hủy theo dõi Channel
**C:** Channel Subscribe Service + Subscribe UI

**A:**
- User tìm kiếm channel hoặc nhấn link
- Xem preview channel (tên, mô tả, số subscriber, bài gần đây)
- Nhấn "Theo dõi" để subscribe
- Nhấn "Hủy theo dõi" để unsubscribe
- Channel xuất hiện trong danh sách conversations

**R:**
- UserChannels record trong SQL Server
- Bài đăng mới từ channel sẽ push notification
- Số subscriber cập nhật real-time

---

### REQ-CHAN-003: Đăng bài lên Channel
**C:** Channel Post Service + Channel Composer UI

**A:**
- Chỉ Admin/Owner mới có quyền đăng bài
- Soạn bài: hỗ trợ text + media + file (kế thừa từ GĐ2)
- Preview trước khi đăng
- Đăng ngay hoặc lên lịch đăng sau
- Chỉnh sửa/xóa bài đã đăng

**R:**
- Bài đăng được push đến tất cả subscribers qua SignalR
- Lưu vào MongoDB như một loại message đặc biệt
- Subscribers nhận notification

---

### REQ-CHAN-004: Đếm lượt xem bài đăng
**C:** View Count Service + View Counter UI

**A:**
- Tự động track khi subscriber xem bài (message on screen)
- Debounce để tránh duplicate counts
- Hiển thị số lượt xem dưới mỗi bài trong channel
- Admin xem analytics chi tiết: views theo thời gian

**R:**
- View count lưu trong MongoDB
- Hiển thị rõ ràng dưới mỗi post
- Không track view của chính Admin/Owner

---

### REQ-CHAN-005: Reactions trên Channel
**C:** Channel Reaction Service + Reaction UI (kế thừa GĐ2)

**A:**
- Subscribers có thể react emoji lên bài đăng
- Không thể comment (channel là một chiều)
- Admin xem tổng hợp reactions
- Forward bài từ channel sang chat cá nhân/nhóm

**R:**
- Reactions aggregate được đếm và hiển thị
- Tương tự reaction system của GĐ2 nhưng read-only cho subscribers

---

### REQ-CHAN-006: Khám phá Channel
**C:** Channel Discovery Service + Explore UI

**A:**
- Màn hình "Khám phá" hiển thị public channels
- Phân loại theo chủ đề (Tin tức, Giải trí, Công nghệ...)
- Tìm kiếm channel theo tên, mô tả
- Hiển thị: ảnh đại diện, tên, số subscriber, preview bài mới nhất
- Gợi ý channel dựa trên channels đang follow

**R:**
- Trang khám phá load nhanh với caching
- Search với full-text index
- Tăng khả năng discovery cho channel owners

---

## 5️⃣ Module: Thông báo & Cài đặt Nhóm/Channel

### REQ-NOTIF-001: Cài đặt thông báo riêng cho từng nhóm/channel
**C:** Notification Settings Service + Per-Group Settings UI

**A:**
- Mute nhóm/channel (tắt tất cả thông báo)
- Tùy chọn: Tất cả tin nhắn / Chỉ @mention / Không có
- Đặt thời hạn mute (8 giờ / 1 tuần / Vĩnh viễn)
- Tùy chỉnh âm thanh thông báo riêng

**R:**
- Settings lưu trong UserGroups/UserChannels
- Hệ thống notification filter đúng theo settings
- Badge count điều chỉnh theo settings

---

### REQ-NOTIF-002: Notification aggregation cho nhóm
**C:** Notification Aggregator + Push Service

**A:**
- Nếu có nhiều tin nhắn trong nhóm khi offline, gom thành một notification
- Hiển thị: "[Tên nhóm]: 5 tin nhắn mới"
- Không spam nhiều notification riêng lẻ

**R:**
- Push notification gọn gàng, không gây phiền
- Tăng UX đặc biệt cho nhóm nhiều thành viên

---

## 6️⃣ Module: Hạ tầng mở rộng cho Nhóm lớn

### REQ-SCALE-001: Redis Pub/Sub cho Group Messaging
**C:** Redis Message Broker + SignalR Backplane

**A:**
- Tích hợp Redis làm SignalR backplane
- Khi gửi tin nhắn nhóm, publish vào Redis topic
- Tất cả server instances subscribe và fan-out đến clients kết nối
- Xử lý nhóm có hàng nghìn thành viên

**R:**
- Hệ thống horizontal scalable
- Message delivery đảm bảo ngay cả khi nhiều server instances
- Không bottleneck tại một server duy nhất

---

### REQ-SCALE-002: Pagination & Lazy loading cho nhóm lớn
**C:** Member List Service + Message History Optimization

**A:**
- Danh sách thành viên load theo page (50 mỗi lần)
- Lịch sử chat nhóm load với cursor-based pagination
- Lazy load media trong chat nhóm
- Cache danh sách thành viên phổ biến trong Redis

**R:**
- App mượt mà ngay cả với nhóm 10,000 thành viên
- Không tải dữ liệu thừa
- Redis cache giảm tải database

---

## 📊 Task Mapping & Priority

### 🔴 Priority 1 - Group Foundation (Tuần 1-3)
**Tasks:**
1. Thiết kế và migrate SQL Server schema (Groups, UserGroups, Roles)
2. Group Service: CRUD cơ bản (REQ-GRP-001, 002, 006)
3. Member Management: Add/Remove (REQ-GRP-003, 004)
4. Permission System 3 cấp (REQ-PERM-001)
5. Group Chat UI (Web + Mobile) — hiển thị tên, avatar sender (REQ-GCHAT-001)
6. SignalR Group hub (fan-out messages đến group)
7. Redis backplane setup (REQ-SCALE-001)

**Deliverable:** Tạo nhóm, nhắn tin nhóm cơ bản với phân quyền

---

### 🟠 Priority 2 - Group Management (Tuần 4-6)
**Tasks:**
1. Invite Link system (REQ-GRP-005)
2. Mute & Ban (REQ-PERM-002)
3. Pin Messages (REQ-PERM-003)
4. Group Settings nâng cao (REQ-PERM-004)
5. @Mention với notification (REQ-GCHAT-002)
6. Read receipts trong nhóm (REQ-GCHAT-003)
7. Member List UI với online status (REQ-GCHAT-005)

**Deliverable:** Quản trị nhóm đầy đủ, tương tác phong phú

---

### 🟡 Priority 3 - Channels (Tuần 7-9)
**Tasks:**
1. Channel Service: Create/Subscribe (REQ-CHAN-001, 002)
2. Channel Post Composer (REQ-CHAN-003)
3. View Count tracking (REQ-CHAN-004)
4. Channel Reactions (REQ-CHAN-005)
5. Channel Explore/Discovery UI (REQ-CHAN-006)
6. Notification settings cho Channel (REQ-NOTIF-001)
7. Scheduled post feature

**Deliverable:** Channels hoạt động hoàn chỉnh

---

### 🟢 Priority 4 - Polish & Scale (Tuần 10-12)
**Tasks:**
1. Group search (REQ-GCHAT-004)
2. Notification aggregation (REQ-NOTIF-002)
3. Pagination & lazy loading cho nhóm lớn (REQ-SCALE-002)
4. Performance testing với nhóm nhiều người
5. Load testing SignalR + Redis
6. Bug fixes và UI polish
7. End-to-end testing tất cả flows

**Deliverable:** System ổn định, scale tốt, sẵn sàng mở rộng user base

---

## 🗄️ Database Schema Updates

### SQL Server — New & Updated Tables
```
Groups:
  Id, Name, Description, AvatarUrl,
  Type (Group/Channel), OwnerId,
  IsPublic, CreatedAt

UserGroups:
  UserId, GroupId,
  Role (Owner/Admin/Member),
  JoinedAt, MutedUntil, IsBanned,
  UnreadCount, LastReadAt

GroupSettings:
  GroupId,
  WhoCanSendMessage, WhoCanAddMember,
  WhoCanEditInfo, RequireApprovalToJoin

GroupInviteLinks:
  Id, GroupId, CreatedBy, Token,
  ExpiresAt, MaxUses, UsedCount, IsRevoked

PinnedMessages:
  GroupId, MessageId, PinnedBy, PinnedAt

Channels:
  Id (FK Groups.Id),
  SubscriberCount, PostCount

UserChannels:
  UserId, ChannelId,
  SubscribedAt, NotificationSetting
```

### MongoDB — Messages Collection (Mở rộng thêm)
```
Messages: {
  ...// các fields từ GĐ1 & GĐ2
  groupId, // nếu là group/channel message
  mentions: [userId], // list user được @mention
  isPinned: boolean,
  isSystemMessage: boolean,
  systemMessageType: "join"|"leave"|"pin"|"rename"|...,
  viewCount: number, // chỉ dùng cho channel posts
  viewedBy: [userId] // sample cho read receipt nhóm nhỏ
}
```

---

## 🔗 API Endpoints — New

### Groups
- POST /api/groups — Tạo nhóm
- GET /api/groups/{id} — Chi tiết nhóm
- PUT /api/groups/{id} — Cập nhật thông tin nhóm
- DELETE /api/groups/{id} — Giải tán nhóm
- GET /api/groups/{id}/members — Danh sách thành viên
- POST /api/groups/{id}/members — Thêm thành viên
- DELETE /api/groups/{id}/members/{userId} — Xóa/rời nhóm
- PUT /api/groups/{id}/members/{userId}/role — Thay đổi role
- POST /api/groups/{id}/members/{userId}/mute — Mute thành viên
- POST /api/groups/{id}/members/{userId}/ban — Ban thành viên

### Invite Links
- POST /api/groups/{id}/invite-links — Tạo invite link
- GET /api/invite/{token} — Xem preview từ link
- POST /api/invite/{token}/join — Tham gia qua link
- DELETE /api/groups/{id}/invite-links/{linkId} — Revoke link

### Pinned Messages
- GET /api/groups/{id}/pins — Danh sách tin đã ghim
- POST /api/groups/{id}/pins — Ghim tin nhắn
- DELETE /api/groups/{id}/pins/{messageId} — Bỏ ghim

### Channels
- POST /api/channels — Tạo channel
- GET /api/channels/explore — Khám phá channels
- GET /api/channels/search?q={query} — Tìm channel
- POST /api/channels/{id}/subscribe — Theo dõi
- DELETE /api/channels/{id}/subscribe — Hủy theo dõi
- POST /api/channels/{id}/posts — Đăng bài
- POST /api/channels/{id}/posts/{postId}/view — Track view

### SignalR Hub — New Events
- JoinGroup(groupId) — Client join group hub
- LeaveGroup(groupId) — Client leave group hub
- GroupMessageSent(groupId, message) — Gửi tin nhóm
- MemberAdded(groupId, userInfo) — Broadcast thành viên mới
- MemberRemoved(groupId, userId) — Broadcast thành viên rời
- MessagePinned(groupId, message) — Broadcast pin event
- ChannelPostPublished(channelId, post) — Push bài mới

---

## ✅ Definition of Done cho Giai đoạn 3

1. ✅ Tạo nhóm, thêm/xóa thành viên, rời nhóm hoạt động đúng
2. ✅ Phân quyền 3 cấp (Owner / Admin / Member) được enforce chặt chẽ
3. ✅ Invite link có thời hạn và giới hạn lượt dùng
4. ✅ Mute, Ban thành viên hoạt động đúng
5. ✅ Pin message hiển thị đúng và real-time
6. ✅ @Mention notify đúng người
7. ✅ Read receipts nhóm không gây lag
8. ✅ Channel tạo, subscribe, đăng bài, view count hoạt động
9. ✅ Channel Explore tìm kiếm được public channels
10. ✅ Redis backplane đảm bảo message delivery ổn định khi scale
11. ✅ Nhóm 1000 thành viên vẫn hoạt động mượt mà
12. ✅ Notification đúng theo từng cài đặt mute/mention

---

## 🚀 Next Steps

Sau khi hoàn thành Giai đoạn 3:
- Load testing với nhóm lớn (1,000 - 10,000 members)
- Mở rộng beta với 5,000+ users
- Thu thập feedback về group UX
- Chuẩn bị cho **Giai đoạn 4:** Voice Call & Video Call (VoIP với WebRTC)
