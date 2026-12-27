# Ôn vấn đáp – Lương Bảo Yến (TV3)

Phần phụ trách: **Hợp đồng, CCCD, người ở ghép, báo hỏng**.

## 1. Câu phải thuộc: bấm nút thì chuyện gì xảy ra?

> View gọi hàm trong ViewModel → ViewModel gọi Repository → Repository gửi API → Controller → Service kiểm tra và ghi database → ViewModel gọi `notifyListeners()` → View đang `context.watch` nên tự vẽ lại.

- **View**: chỉ hiển thị, không gọi API.
- **ViewModel**: giữ dữ liệu và trạng thái (`isLoading`, `errorMessage`).
- **Repository**: nơi duy nhất gọi API (dùng Dio).
- `context.watch`: nghe thay đổi để vẽ lại. `context.read`: chỉ gọi hàm, không vẽ lại.

## 2. Bảng tra từng màn hình

Hợp đồng: `ContractRepository`, `/api/contracts`, `ContractService`.

| Trên màn hình | View | Biến trong ViewModel | Hàm ViewModel | API | Bảng |
|---|---|---|---|---|---|
| Danh sách hợp đồng | `ContractListView` | `contracts`, `status`, `isLoading` | `load()`, `changeStatus()` | GET `/` | TenancyContracts |
| Chọn phòng trống | `CreateContractView` | `rooms`, `selectedRoom` | `loadRooms()`, `selectRoom()` | GET `/available-rooms` | Rooms |
| Ảnh CCCD khi tạo | `CreateContractView` | `front`, `back` | `pickImage()`, `setImage()` | gửi kèm khi tạo | TenantProfiles |
| Nút Tạo hợp đồng | `CreateContractView` | `isSaving`, `submitError` | `submit()` | POST `/` | Users, TenantProfiles, TenancyContracts, Rooms, MeterReadings, EmailLogs |
| Chi tiết hợp đồng | `ContractDetailView` | `contract` | `load()` | GET `/{id}` | TenancyContracts, ContractMembers |
| Xem ảnh CCCD | `showCitizenImage` (hộp thoại) | (ảnh tải khi mở) | `loadCitizenImage()` | GET `/{id}/cccd/front` hoặc `back` | TenantProfiles + file riêng tư |
| Thêm, xóa người ở ghép | `AddMemberSheet` | `isSaving`, `actionError` | `addMember()`, `removeMember()` | POST, DELETE `/{id}/members` | ContractMembers |
| Gia hạn | `ContractDetailView` | `contract.endDate` | `extend(months)` | POST `/{id}/extend` | TenancyContracts |
| Kết thúc | `ContractDetailView` | `contract.status` | `end()` | POST `/{id}/end` | TenancyContracts, Rooms, Invoices, Notifications |

Báo hỏng: `MaintenanceRepository`, `/api/maintenance-tickets`, `MaintenanceService`.

| Trên màn hình | View | Biến trong ViewModel | Hàm ViewModel | API | Bảng |
|---|---|---|---|---|---|
| Danh sách phiếu | `MaintenanceListView` | `tickets`, `status` | `load()`, `changeStatus()` | GET `/` | MaintenanceTickets |
| Gửi phiếu, tối đa 3 ảnh | `CreateMaintenanceView` | `images`, `canAddImage`, `isSaving` | `addImage()`, `submit()` | POST `/` | MaintenanceTickets, MaintenanceImages, Notifications |
| Chi tiết và ảnh | `MaintenanceDetailView` | `ticket` | `load()`, `image()` | GET `/{id}`, `/{id}/images/{imageId}` | MaintenanceTickets, MaintenanceImages |
| Hủy (khách) | `MaintenanceDetailView` | `ticket.status` | `cancel()` | POST `/{id}/cancel` | MaintenanceTickets, Notifications |
| Tiếp nhận, hoàn tất (chủ trọ) | `MaintenanceDetailView` | `ticket.status` | `accept()`, `complete()` | POST `/{id}/accept`, `/complete` | MaintenanceTickets, Notifications |

## 3. Các ràng buộc và lý do

| Ràng buộc | Vì sao | Sai thì trả |
|---|---|---|
| Họ tên 2–100 ký tự, chỉ gồm chữ | Tên không thể là số | 400 |
| SĐT 10 số, bắt đầu bằng 0 | SĐT là tên đăng nhập | 400 |
| CCCD đúng 12 số | Chuẩn CCCD gắn chip | 400 |
| Email có tên miền đầy đủ | Để gửi được tài khoản | 400 |
| Ảnh là JPG/PNG thật, tối đa 5MB | Đổi đuôi file vẫn bị phát hiện, vì đọc nội dung file | 400 |
| Thời hạn 1–60 tháng, giá thuê > 0, cọc và chỉ số ≥ 0 | Tránh dữ liệu vô lý | 400 |
| Ngày bắt đầu từ 5 năm trước đến 1 năm tới | Cho nhập hợp đồng cũ, chặn gõ nhầm năm | 400 |
| Phòng phải của chủ trọ đang đăng nhập | Không đụng dữ liệu người khác | 403 |
| Phòng phải đang Trống | Một phòng chỉ có 1 hợp đồng hiệu lực | 409 |
| Một người (theo SĐT và CCCD) chỉ đứng tên 1 hợp đồng hiệu lực | Đổi SĐT khác cũng không lách được | 409 |
| Khách đứng tên + ở ghép ≤ sức chứa | Đúng số người phòng cho phép | 409 |
| CCCD không trùng trong cùng hợp đồng | Không khai một người 2 lần | 409 |
| Còn nợ thì cảnh báo trước khi kết thúc | Chủ trọ biết để quyết định | 409, bấm xác nhận mới kết thúc |
| Hợp đồng đã kết thúc không sửa được | Giữ nguyên lịch sử | 409 |
| Phiếu chỉ đi: Mới gửi → Đang xử lý → Hoàn tất, hoặc Mới gửi → Đã hủy | Không nhảy cóc trạng thái | 409 |

**Nhớ mã lỗi:** 400 dữ liệu sai · 401 chưa đăng nhập · 403 không có quyền · 404 không tìm thấy · 409 xung đột trạng thái.

## 4. Câu hỏi hay bị hỏi xoáy

**App đã kiểm tra rồi, sao backend phải kiểm tra lại?**
Vì có thể gọi thẳng API mà không qua app. App kiểm tra để báo nhanh, backend kiểm tra để bảo vệ dữ liệu.

**Transaction để làm gì?**
Tạo hợp đồng phải ghi nhiều bảng. Lỗi giữa chừng thì hoàn tác hết, không để lại tài khoản không có hợp đồng. File ảnh không tự hoàn tác, nên code tự xóa ảnh vừa lưu.

**Hai người cùng tạo hợp đồng cho một phòng thì sao?**
Lệnh `UPDATE Rooms ... WHERE Status = 'AVAILABLE'` chỉ thành công một lần. Người sau đổi được 0 dòng nên nhận 409. Có test gửi 2 yêu cầu cùng lúc.

**Sao gửi email sau khi lưu xong?**
Email chậm hoặc lỗi thì hợp đồng vẫn còn. Kết quả gửi được ghi vào EmailLogs. Gửi không được thì app hiện mật khẩu tạm đúng 1 lần cho chủ trọ.

**Mật khẩu lưu thế nào?**
Băm bằng BCrypt, không ai đọc ngược lại được. Mật khẩu tạm là ngẫu nhiên.

**Ảnh CCCD bảo mật thế nào?**
Lưu ở `Storage/cccd`, ngoài `wwwroot`, nên không có đường link công khai. Tên file ngẫu nhiên. Muốn xem phải qua API có kiểm tra quyền: không token 401, sai chủ trọ 403, đúng chủ trọ 200. Khách chỉ xem được ảnh của chính mình khi còn hợp đồng.

**Khách hết hợp đồng thì mất quyền thế nào?**
Backend: `ActiveContractMiddleware` trả 403 ngay ở lần gọi API tiếp theo. App: `ContractStatusWatcher` hỏi lại trạng thái mỗi 30 giây và khi mở lại app, hết hợp đồng thì đưa về trang chủ. Tài khoản vẫn đăng nhập được để tìm phòng mới.

**Hợp đồng quá ngày kết thúc có tự đóng không?**
Không. App ghi "Quá hạn" ở danh sách, chủ trọ tự chọn gia hạn hoặc kết thúc, vì thực tế khách có thể còn ở và còn nợ.

**Khách cũ thuê lại thì sao?**
Dùng lại tài khoản cũ theo SĐT, CCCD phải khớp. Không thấy hóa đơn, phiếu và thông báo của hợp đồng cũ.

**Sao có chỉ số điện nước "tháng 0"?**
Để lưu số ban đầu lúc dọn vào. Tháng đầu lấy làm "số cũ", và không xuất hóa đơn nhầm được vì hóa đơn chỉ nhận tháng 1–12.

**Người ở ghép có tài khoản không?**
Không. Chỉ người đứng tên hợp đồng có tài khoản.

**Sao database không có ràng buộc "mỗi phòng 1 hợp đồng ACTIVE"?**
Hiện chặn bằng transaction và lệnh UPDATE có điều kiện. Có thể thêm unique index có điều kiện để chắc hơn, đây là hướng cải tiến.

## 5. RAG nói trong 1 phút

1. Khách hỏi. Hệ thống lấy hợp đồng hiệu lực để biết đang thuê của **chủ trọ nào**, chỉ tìm nội quy của người đó.
2. `QueryRouter` phân loại. Chào hỏi hoặc hỏi về phòng của mình thì trả lời ngay, không gọi AI.
3. Tìm trong **Redis**. Có sẵn thì trả lời luôn.
4. Chưa có thì tìm bằng 2 cách: từ khóa (FTS5) và ý nghĩa (vector bge-m3), rồi trộn bằng RRF.
5. Chấm điểm lại, giữ tối đa 4 đoạn có điểm từ 0,35.
6. Không đủ bằng chứng thì nói chưa có thông tin, không bịa.
7. Đủ thì gửi câu hỏi và các đoạn nội quy cho LLM (NVIDIA → Gemini → Ollama).
8. Kiểm tra câu trả lời có khớp nội quy, kèm trích dẫn, rồi lưu Redis 24 giờ.

**Nội quy đổi thì cache cũ sao?** Khóa cache có số phiên bản nội quy, đổi nội quy là đổi khóa.
**Redis tắt thì sao?** Vẫn chạy, chỉ chậm hơn.
**Bước chấm điểm lại dùng gì?** Code gọi mô hình qua Ollama để chấm 0–1. Ollama tắt thì giữ thứ tự của bước trộn.

## 6. Demo phần của Yến

Tài khoản: chủ trọ `0900000001`, khách đang ở `0910000001`, khách đã hết hợp đồng `0910000004`. Mật khẩu mẫu xem `AppDbSeeder.DemoPassword`.

**Phút 3–4 (chủ trọ 0900000001)**
1. Hợp đồng → Tạo hợp đồng → phòng 102.
2. Nhập thử tên `12345` để cho thấy ô báo đỏ, rồi sửa đúng.
3. Chụp 2 mặt CCCD → Tạo → chỉ tài khoản và mật khẩu tạm.
4. Mở chi tiết → Xem mặt trước CCCD.

**Phút 5–6 (khách 0910000001)**
1. Báo hỏng → gửi phiếu kèm ảnh.
2. Chủ trọ mở chuông → Tiếp nhận → Hoàn tất. Khách mở chuông thấy kết quả.

**Nếu còn giờ:** chủ trọ 2 (`0900000002`) kết thúc hợp đồng phòng 101 để thấy cảnh báo nợ. Đăng nhập `0910000004` để thấy khách hết hợp đồng chỉ còn mục tìm phòng.
