# Sprint 3 — RAG cache, phân quyền và APK demo

## Benchmark cục bộ

Máy Windows, Intel Core i5-10300H, RAM 15,8 GiB. Backend Development dùng SQLite tạm và Redis 7 chạy trong Docker trên cùng máy. Câu hỏi kiểm thử là “Mấy giờ đóng cổng?”. Ollama không được sử dụng trong phép đo này. Backend trích xuất câu trả lời từ nội quy.

| Phép đo | Kết quả |
| --- | ---: |
| Cache miss đầu tiên, backend | 12.779 ms |
| Cache hit làm nóng, backend | 17 ms |
| Redis hit dưới tải | 20/20 |
| Số yêu cầu đồng thời | 10 |
| Backend p50 / p95 | 7 / 17 ms |
| Client p50 / p95 | 27,95 / 136,20 ms |
| Thông lượng, gồm chi phí tạo worker PowerShell | 48,97 yêu cầu/giây |

Sau khi tắt container Redis thử nghiệm, câu hỏi đã có trong RAM vẫn trả đúng trong 7 ms ở backend. Câu hỏi mới được trả từ nội quy trong 10.126 ms.

Tái lập bằng PowerShell 7. Dùng Redis riêng và SQLite mới để lần hỏi đầu tiên là cache miss.

```powershell
docker run --rm --name smartstay-bench-redis -p 127.0.0.1:16379:6379 redis:7-alpine
```

Trong terminal backend, từ thư mục gốc:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__Redis = '127.0.0.1:16379'
$env:ConnectionStrings__DefaultConnection = 'Data Source=' + (Join-Path ([IO.Path]::GetTempPath()) ("smartstay-bench-" + [guid]::NewGuid() + ".db"))
$env:Ollama__BaseUrl = 'http://127.0.0.1:1'
$env:Llm__Provider = 'Ollama'
dotnet run --project backend/RentalManagement.MobileApi --no-launch-profile --urls http://127.0.0.1:5133
```

Đợi API health trả thành công rồi chạy `pwsh -File tools/Measure-RagCache.ps1` ở terminal khác.

## Phân quyền API

| API GET | Guest | Chủ trọ | Khách có HĐ | Khách hết HĐ |
| --- | ---: | ---: | ---: | ---: |
| /api/hostels/nearby | 200 | 200 | 200 | 200 |
| /api/auth/me | 401 | 200 | 200 | 200 |
| /api/notifications | 401 | 200 | 200 | 403 |
| /api/contracts | 401 | 200 | 200 | 403 |
| /api/invoices | 401 | 200 | 200 | 403 |
| /api/maintenance-tickets | 401 | 200 | 200 | 403 |
| /api/rag/documents | 401 | 200 | 403 | 403 |

Trạng thái hết hợp đồng được thử bằng cùng token của khách sau khi chủ trọ kết thúc hợp đồng mẫu.

## APK demo qua USB

Từ `mobile_app`, build APK thử với `flutter build apk --debug --no-pub --dart-define=API_BASE_URL=http://127.0.0.1:5133`. Trên máy tính đang chạy backend cổng 5133, kết nối điện thoại đã bật USB debugging rồi chạy:

```powershell
adb devices
adb reverse tcp:5133 tcp:5133
adb install -r build/app/outputs/flutter-apk/app-debug.apk
```

Kịch bản kiểm tra trên máy thật: mở bản đồ, đăng nhập chủ trọ và khách thuê, mở thông báo đến đúng chi tiết, hỏi nội quy hai lần để thấy trạng thái cache, rồi thử kết thúc hợp đồng trên dữ liệu riêng.

Phép đo còn lại: chạy LLM thật để so sánh Gemini/Ollama, ghi số token và kiểm tra kịch bản LLM lỗi hoặc hết hạn mức. Kết quả cache cục bộ ở trên chỉ đại diện cho câu hỏi đã được lưu.
