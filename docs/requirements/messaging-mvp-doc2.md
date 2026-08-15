# Tài liệu Giai đoạn 2: Tăng cường Trải nghiệm Nhắn tin

## 📋 Tổng quan

**Mục tiêu:** Mở rộng khả năng nhắn tin với media (hình ảnh, video, voice), tương tác tin nhắn phong phú, và cải thiện trải nghiệm tổng thể

**Thời gian dự kiến:** 2-3 tháng

**Tech Stack (tiếp tục từ Giai đoạn 1):**
- Backend: .NET Core 8.0 (Web API + SignalR)
- Frontend Web: React 19+
- Mobile: React Native
- Database: SQL Server + MongoDB
- **Thêm mới:** Azure Blob Storage / AWS S3 cho media, FFmpeg cho xử lý video

**Điều kiện tiên quyết:**
- Giai đoạn 1 đã hoàn thành và stable
- Có ít nhất 50-100 beta users đang sử dụng
- Performance metrics đạt yêu cầu (message delivery < 1s)

---

## 🎯 Requirements Breakdown theo C-A-R

---

## 1️⃣ Module: Media Messaging - Hình ảnh & Video

### REQ-MEDIA-001: Gửi hình ảnh
**C:** Media Upload Service (Backend) + Image Picker UI (Web/Mobile) + Blob Storage

**A:**
- Người dùng chọn hình ảnh từ thư viện hoặc chụp mới
- Hiển thị preview trước khi gửi
- Có tùy chọn: Gửi nhanh (nén) hoặc Chất lượng gốc
- Upload lên Blob Storage
- Tạo thumbnail cho hiển thị nhanh
- Gửi message với URL hình ảnh qua SignalR

**R:**
- Hình ảnh được lưu an toàn trên cloud storage
- Thumbnail load nhanh trong conversation list
- Full image load on demand khi người dùng xem
- Message type = "image" được lưu trong MongoDB

---

### REQ-MEDIA-002: Nhận và hiển thị hình ảnh
**C:** Image Viewer Component + Progressive Loading

**A:**
- Hiển thị thumbnail mờ ngay lập tức (blur placeholder)
- Progressive loading cho hình ảnh full size
- Tap để xem full screen với zoom/pan
- Swipe để xem hình ảnh trước/sau
- Download về máy

**R:**
- Trải nghiệm xem ảnh mượt mà như Instagram/Telegram
- Tiết kiệm bandwidth với lazy loading
- CDN để tăng tốc độ tải

---

### REQ-MEDIA-003: Gửi nhiều hình ảnh cùng lúc
**C:** Multi-upload Manager + Batch Upload UI

**A:**
- Chọn tối đa 10 hình ảnh cùng lúc
- Hiển thị progress bar cho từng ảnh
- Upload song song (parallel)
- Có thể cancel từng ảnh riêng lẻ
- Gửi dạng album (grouped messages)

**R:**
- Upload nhanh chóng và hiệu quả
- UI hiển thị rõ ràng tiến trình
- Messages được group lại trong chat UI

---

### REQ-MEDIA-004: Gửi video
**C:** Video Upload Service + Video Compressor + Video Picker UI

**A:**
- Người dùng chọn video từ thư viện hoặc quay mới
- Hiển thị preview và duration
- Tự động nén video nếu > 50MB
- Tạo thumbnail từ frame đầu tiên
- Upload lên Blob Storage
- Gửi message với video URL

**R:**
- Video được lưu trữ hiệu quả
- Giới hạn size hợp lý (tối đa 100MB sau nén)
- Thumbnail preview trong chat

---

### REQ-MEDIA-005: Xem video inline
**C:** Video Player Component + Streaming Service

**A:**
- Hiển thị thumbnail + play button trong chat
- Tap để play video inline (không mở app khác)
- Controls: play/pause, seek, volume, fullscreen
- Adaptive streaming nếu có thể
- Download video về máy

**R:**
- Trải nghiệm xem video mượt mà
- Hỗ trợ nhiều format (mp4, mov, avi)
- Tiết kiệm data với streaming

---

### REQ-MEDIA-006: Xử lý Media offline
**C:** Upload Queue Manager + Retry Mechanism

**A:**
- Nếu mất mạng khi đang upload, lưu vào queue
- Tự động retry khi có mạng trở lại
- Hiển thị trạng thái "đang upload" rõ ràng
- Cho phép cancel upload

**R:**
- Không bị mất media khi upload
- UX tốt ngay cả khi network không ổn định

---

## 2️⃣ Module: Voice Messages

### REQ-VOICE-001: Ghi âm tin nhắn thoại
**C:** Audio Recorder Service + Record UI Component

**A:**
- Chạm và giữ nút mic để bắt đầu ghi
- Hiển thị waveform animation khi đang ghi
- Hiển thị thời lượng real-time
- Swipe lên để khóa (hands-free recording)
- Swipe trái để hủy
- Thả ra để gửi

**R:**
- Giao diện ghi âm trực quan như Telegram/WhatsApp
- File âm thanh format .m4a hoặc .ogg
- Tối đa 5 phút mỗi tin nhắn thoại

---

### REQ-VOICE-002: Gửi voice message
**C:** Audio Upload Service + Waveform Generator

**A:**
- Tự động compress audio file
- Upload lên Blob Storage
- Tạo waveform visualization data
- Gửi message với audio URL + waveform data

**R:**
- File audio nhỏ gọn (< 1MB cho 1 phút)
- Có waveform để hiển thị trong chat

---

### REQ-VOICE-003: Phát voice message
**C:** Audio Player Component + Playback Controls

**A:**
- Hiển thị waveform với duration
- Tap để play/pause
- Hiển thị playback progress
- Tua nhanh bằng cách tap vào waveform
- Speed control (1x, 1.5x, 2x)
- Play tự động message tiếp theo (tùy chọn)

**R:**
- Trải nghiệm nghe thoại tốt
- Waveform visualization đẹp mắt
- Có thể nghe nhanh với speed control

---

## 3️⃣ Module: Tương tác với Tin nhắn

### REQ-INTERACT-001: Reply (Trả lời tin nhắn)
**C:** Reply Service + Reply UI Component

**A:**
- Swipe right hoặc long-press message để reply
- Hiển thị preview message được reply ở trên input box
- Có nút X để cancel reply
- Gửi message với replyToMessageId
- Hiển thị quoted message trong chat bubble

**R:**
- Message được link với message gốc
- Tap vào quoted message để scroll đến message gốc
- UI rõ ràng, dễ hiểu맥락 cuộc trò chuyện

---

### REQ-INTERACT-002: Forward (Chuyển tiếp)
**C:** Forward Service + Contact Selector UI

**A:**
- Long-press message, chọn "Forward"
- Chọn 1 hoặc nhiều conversations để forward
- Có thể forward nhiều messages cùng lúc (multi-select)
- Có thể thêm comment khi forward
- Gửi message đến các conversations đã chọn

**R:**
- Messages được duplicate đến conversations khác
- Giữ nguyên format và media
- Có indicator "Forwarded" trong message

---

### REQ-INTERACT-003: Edit (Chỉnh sửa)
**C:** Message Edit Service + Edit UI

**A:**
- Long-press message của mình, chọn "Edit"
- Input box hiển thị nội dung cũ để chỉnh sửa
- Chỉ cho phép edit trong 15 phút sau khi gửi
- Chỉ edit được text message, không edit media
- Gửi update qua SignalR

**R:**
- Message được update trong database (MongoDB)
- Hiển thị label "edited" dưới message
- Real-time update ở người nhận
- Lưu edit history (optional)

---

### REQ-INTERACT-004: Delete (Xóa tin nhắn)
**C:** Message Delete Service + Delete UI

**A:**
- Long-press message, chọn "Delete"
- Tùy chọn: "Delete for me" hoặc "Delete for everyone"
- Delete for everyone chỉ có trong 1 giờ
- Xác nhận trước khi xóa
- Gửi delete event qua SignalR

**R:**
- Delete for me: Message bị ẩn ở client, vẫn tồn tại ở người khác
- Delete for everyone: Message thay bằng "Message was deleted"
- Real-time update cho tất cả participants

---

### REQ-INTERACT-005: Reactions (Bày tỏ cảm xúc)
**C:** Reaction Service + Reaction Picker UI

**A:**
- Long-press message, hiện emoji picker
- Chọn emoji để react
- Có 6 quick reactions (❤️ 👍 😂 😮 😢 🙏)
- Có thể react nhiều emoji khác nhau
- Tap vào reaction để xem ai đã react

**R:**
- Reactions hiển thị dưới message dạng bubble
- Real-time update qua SignalR
- Lưu trong MongoDB: messageId + userId + emoji
- Giới hạn tối đa 10 reactions/user cho 1 message

---

## 4️⃣ Module: Stickers & GIFs

### REQ-STICKER-001: Gửi sticker
**C:** Sticker Service + Sticker Panel UI

**A:**
- Tap icon sticker trong input toolbar
- Hiển thị sticker panel với các pack
- Chọn sticker để gửi
- Gửi như một message type riêng

**R:**
- Stickers được lưu sẵn trên server
- Load nhanh với CDN
- Message type = "sticker"

---

### REQ-STICKER-002: Quản lý sticker packs
**C:** Sticker Pack Manager + Sticker Store UI

**A:**
- Xem danh sách sticker packs có sẵn
- Download/add sticker pack về
- Quản lý sticker packs của mình
- Sắp xếp thứ tự packs

**R:**
- User có thể customize sticker collection
- Sticker packs được lưu trong user preferences

---

### REQ-GIF-001: Tìm và gửi GIF
**C:** GIF Search Service (Giphy/Tenor API) + GIF Picker UI

**A:**
- Tap icon GIF trong input toolbar
- Tìm kiếm GIF bằng keywords
- Preview GIF trong picker
- Chọn GIF để gửi
- URL được lưu, không upload lại

**R:**
- Tích hợp API Giphy hoặc Tenor
- GIF load nhanh trong chat
- Message type = "gif"

---

## 5️⃣ Module: Cải thiện Hệ thống

### REQ-IMPROVE-001: Push Notifications nâng cao
**C:** Notification Service + Firebase Cloud Messaging / APNs

**A:**
- Rich notifications với preview nội dung
- Hiển thị image/video thumbnail trong notification
- Action buttons: Reply, Mark as Read
- Grouped notifications theo conversation
- Custom notification sounds

**R:**
- User nhận thông báo kịp thời
- Có thể reply nhanh từ notification
- Notification settings chi tiết (mute, customize)

---

### REQ-IMPROVE-002: Offline message queue
**C:** Local Database (SQLite) + Sync Service

**A:**
- Messages đang gửi được lưu local nếu offline
- Tự động sync khi online trở lại
- Hiển thị pending messages khác màu
- Retry mechanism với exponential backoff

**R:**
- Không bị mất tin nhắn khi offline
- Trải nghiệm liền mạch offline-to-online

---

### REQ-IMPROVE-003: Message search
**C:** Search Service + Search UI

**A:**
- Search bar trong conversation
- Tìm kiếm theo text content
- Highlight kết quả tìm được
- Scroll to message khi chọn result
- Full-text search trong tất cả conversations

**R:**
- Tìm kiếm nhanh với MongoDB text index
- Hiển thị context xung quanh keyword
- Pagination cho kết quả nhiều

---

### REQ-IMPROVE-004: Read receipts control
**C:** Privacy Settings + Read Receipt Manager

**A:**
- Thêm setting: Bật/tắt read receipts
- Nếu tắt, không gửi "read" status
- Nếu tắt, cũng không thấy read receipts của người khác
- Per-conversation settings (optional)

**R:**
- User có control về privacy
- Settings được lưu trong user preferences
- Real-time effect

---

### REQ-IMPROVE-005: Message delivery optimization
**C:** Message Queue + Batch Processing

**A:**
- Implement message queue cho high traffic
- Batch multiple updates thành một SignalR call
- Compression cho message payload
- Debounce typing indicators

**R:**
- Giảm số lượng SignalR calls
- Tăng performance khi có nhiều messages
- Giảm bandwidth usage

---

## 6️⃣ Module: File Sharing

### REQ-FILE-001: Gửi file tài liệu
**C:** File Upload Service + File Picker UI

**A:**
- Chọn file từ device (PDF, DOCX, XLSX, ZIP...)
- Hiển thị file info: name, size, type
- Upload lên Blob Storage
- Tạo message với file metadata

**R:**
- Hỗ trợ file tối đa 100MB
- Hiển thị icon theo file type
- Download file về máy

---

### REQ-FILE-002: Preview file inline
**C:** File Preview Service + Viewer Components

**A:**
- PDF: Hiển thị viewer inline
- Images: Hiển thị full-size
- Docs: Option để preview hoặc download
- Videos: Inline player

**R:**
- Preview được hỗ trợ cho các format phổ biến
- Fallback: Download nếu không preview được

---

## 7️⃣ Module: UI/UX Enhancements

### REQ-UX-001: Message context menu
**C:** Context Menu Component

**A:**
- Long-press message để hiện context menu
- Các options: Reply, Forward, Edit, Delete, Copy, React
- Smooth animation
- Adaptive position (không bị che bởi keyboard)

**R:**
- Menu đẹp, dễ sử dụng
- Tất cả actions trong một chỗ

---

### REQ-UX-002: Loading states & skeletons
**C:** Skeleton Components + Loading Indicators

**A:**
- Skeleton screens khi load conversations
- Skeleton cho messages đang load
- Smooth transition từ skeleton sang real content
- Shimmer effect

**R:**
- App cảm giác nhanh hơn với skeleton
- Không có blank screens

---

### REQ-UX-003: Error handling & retry UI
**C:** Error Boundary + Error Toast/Modal

**A:**
- Hiển thị error messages user-friendly
- Retry button cho failed uploads
- Network error indicators
- Fallback UI khi có lỗi

**R:**
- User hiểu được lỗi gì đang xảy ra
- Có cách để recover từ errors

---

### REQ-UX-004: Swipe gestures
**C:** Gesture Handler + Swipe Actions

**A:**
- Swipe right trên message để reply nhanh
- Swipe left trên conversation để delete/archive
- Smooth animations
- Haptic feedback

**R:**
- Trải nghiệm native-app smooth
- Interactions nhanh chóng

---

## 📊 Task Mapping & Priority

### 🔴 Priority 1 - Media Foundation (Tuần 1-4)
**Tasks:**
1. Setup Blob Storage (Azure/AWS S3)
2. Media Upload Service (REQ-MEDIA-001, 004, 006)
3. Image picker & preview UI (REQ-MEDIA-001)
4. Image viewer component (REQ-MEDIA-002)
5. Video upload & compression (REQ-MEDIA-004)
6. Video player component (REQ-MEDIA-005)
7. Multi-image upload (REQ-MEDIA-003)
8. CDN integration

**Deliverable:** Có thể gửi/nhận hình ảnh và video

---

### 🟠 Priority 2 - Voice Messages (Tuần 5-6)
**Tasks:**
1. Audio recorder implementation (REQ-VOICE-001)
2. Audio upload service (REQ-VOICE-002)
3. Waveform generation
4. Audio player component (REQ-VOICE-003)
5. Speed control playback
6. Recording UI polish

**Deliverable:** Có thể gửi/nhận voice messages với waveform

---

### 🟡 Priority 3 - Message Interactions (Tuần 7-9)
**Tasks:**
1. Reply functionality (REQ-INTERACT-001)
2. Forward functionality (REQ-INTERACT-002)
3. Edit messages (REQ-INTERACT-003)
4. Delete messages (REQ-INTERACT-004)
5. Reactions system (REQ-INTERACT-005)
6. Context menu UI (REQ-UX-001)
7. Swipe gestures (REQ-UX-004)

**Deliverable:** Full message interaction capabilities

---

### 🟢 Priority 4 - Stickers, Files & Polish (Tuần 10-12)
**Tasks:**
1. Sticker system (REQ-STICKER-001, 002)
2. GIF integration (REQ-GIF-001)
3. File sharing (REQ-FILE-001, 002)
4. Message search (REQ-IMPROVE-003)
5. Push notifications upgrade (REQ-IMPROVE-001)
6. Offline queue (REQ-IMPROVE-002)
7. Loading states & skeletons (REQ-UX-002, 003)
8. Performance optimization (REQ-IMPROVE-005)
9. Read receipts control (REQ-IMPROVE-004)

**Deliverable:** Feature-complete messaging platform

---

## 🗄️ Database Schema Updates

### MongoDB - Messages Collection (Mở rộng)
```
Messages: {
  _id,
  conversationId,
  senderId,
  content, // null nếu là media
  type: "text" | "image" | "video" | "voice" | "sticker" | "gif" | "file",
  mediaUrl, // URL từ Blob Storage
  thumbnailUrl, // Cho image/video
  metadata: {
    duration, // Cho video/voice
    size, // File size
    dimensions, // Cho image/video
    waveform, // Cho voice
    fileName, // Cho file
    mimeType
  },
  replyTo: messageId, // Nếu là reply
  reactions: [{userId, emoji}],
  status,
  isEdited: boolean,
  editedAt,
  createdAt,
  readAt,
  deletedForUsers: [userId] // Soft delete
}
```

### SQL Server - New Tables
```
StickerPacks: Id, Name, IconUrl, CreatedAt
Stickers: Id, PackId, ImageUrl, Order
UserStickerPacks: UserId, PackId, AddedAt
```

---

## 🔗 API Endpoints - New & Updated

### Media
- POST /api/media/upload-image - Upload hình ảnh
- POST /api/media/upload-video - Upload video
- POST /api/media/upload-audio - Upload voice message
- POST /api/media/upload-file - Upload file
- GET /api/media/{id}/thumbnail - Lấy thumbnail
- DELETE /api/media/{id} - Xóa media

### Messages (Mở rộng)
- PUT /api/messages/{id} - Edit message
- DELETE /api/messages/{id} - Delete message
- POST /api/messages/{id}/react - Add reaction
- DELETE /api/messages/{id}/react - Remove reaction
- POST /api/messages/{id}/forward - Forward message
- GET /api/messages/search?q={query} - Search messages

### Stickers & GIFs
- GET /api/stickers/packs - Danh sách sticker packs
- POST /api/stickers/packs/{id}/add - Add pack
- GET /api/gifs/search?q={query} - Search GIFs (proxy Giphy)

### SignalR Hub (Mở rộng)
- SendMediaMessage(conversationId, mediaUrl, type, metadata)
- EditMessage(messageId, newContent)
- DeleteMessage(messageId, deleteForEveryone)
- AddReaction(messageId, emoji)
- RemoveReaction(messageId, emoji)

---

## ✅ Definition of Done cho Giai đoạn 2

Giai đoạn 2 được coi là hoàn thành khi:

1. ✅ Có thể gửi/nhận hình ảnh với chất lượng tốt
2. ✅ Có thể gửi/nhận video với compression tự động
3. ✅ Có thể ghi và gửi voice messages với waveform
4. ✅ Reply, Forward, Edit, Delete hoạt động đúng
5. ✅ Reactions hiển thị đẹp và real-time
6. ✅ Stickers và GIFs tích hợp hoàn chỉnh
7. ✅ File sharing hoạt động (tối đa 100MB)
8. ✅ Push notifications với rich content
9. ✅ Message search nhanh và chính xác
10. ✅ Offline queue đảm bảo không mất tin nhắn
11. ✅ UI/UX mượt mà với loading states và error handling tốt
12. ✅ Performance: Media upload < 10s, app vẫn responsive khi nhiều media

---

## 🎨 UI/UX Design Notes

### Message Bubbles Types
- Text: Standard bubble
- Image: Full-width với rounded corners
- Video: Thumbnail + play icon overlay
- Voice: Waveform + duration
- File: Icon + filename + size
- Sticker: No bubble, just sticker
- GIF: No bubble, auto-play

### Interaction Patterns
- Long-press: Context menu
- Swipe right: Quick reply
- Double-tap: Quick react với ❤️
- Tap media: Expand/play

### Loading Indicators
- Uploading media: Progress circle on bubble
- Sending message: Clock icon
- Skeleton screens: Shimmer effect

---

## 🚀 Next Steps

Sau khi hoàn thành Giai đoạn 2:
- Extended beta testing với 500-1000 users
- Performance monitoring và optimization
- Thu thập feedback về UX
- Chuẩn bị cho Giai đoạn 3: Group chat & Channels
