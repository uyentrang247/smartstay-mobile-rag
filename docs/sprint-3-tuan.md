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

## Đo Ollama và kiểm tra chuyển dự phòng

Gọi trực tiếp Ollama local với `qwen3:1.7b`, nội quy mẫu “Cổng chính đóng lúc 23h00”, tắt thinking và giới hạn đầu ra 96 token. Cả ba lượt đều trả đúng 23h00. Số token lấy từ `prompt_eval_count` và `eval_count` của Ollama.

| Lượt | Tổng thời gian HTTP | Nạp model | Token vào | Token ra |
| --- | ---: | ---: | ---: | ---: |
| 1 | 81.268 ms | 55.053 ms | 63 | 15 |
| 2 | 12.498 ms | 11.972 ms | 63 | 15 |
| 3 | 187 ms | 8 ms | 63 | 15 |

Các lượt dùng cùng prompt. Ollama có thể tái sử dụng phần đã xử lý, nên lượt 3 không đại diện cho câu hỏi mới. Đây là thời gian gọi model, tách khỏi benchmark Redis ở trên.

Kiểm tra tích hợp `CompositeLlmClient` ở chế độ Auto, bỏ qua NVIDIA và giả lập Gemini trả HTTP 429. Ứng dụng chuyển sang Ollama thật, trả đúng 23:00 và khai báo provider Ollama. Bài kiểm tra đạt 1/1. Hai test hồi quy cho chuỗi provider cũng đạt.

Gemini chưa có API key trong cấu hình local, nên chưa có số đo Gemini thật, số token Gemini hoặc chi phí API để so sánh.

## Đối chiếu NVIDIA Nemotron 3.5 Lightning và Ollama

Gọi NVIDIA API thật với `nvidia/nemotron-3.5-lightning-30b-a3b` bằng cùng chỉ dẫn, nội quy mẫu và câu hỏi đã dùng cho Ollama: “Nội quy mẫu: Cổng chính đóng lúc 23h00. Câu hỏi: Mấy giờ đóng cổng?”. Cả hai phép đo gọi trực tiếp model, tắt thinking, đặt temperature 0 và giới hạn đầu ra 96 token. Thời gian là thời gian HTTP đo từ máy chạy thử.

| Model | Đúng giờ đóng cổng | HTTP lượt 1 / 2 / 3 | Token vào / ra mỗi lượt |
| --- | ---: | ---: | ---: |
| NVIDIA Nemotron 3.5 Lightning | 3/3 | 1.475 / 1.016 / 863 ms | 55 / 13 |
| Ollama qwen3:1.7b | 3/3 | 81.268 / 12.498 / 187 ms | 63 / 15 |

NVIDIA trả HTTP 200 ở cả ba lượt và trả lời “Cổng chính đóng lúc 23h00.” Số token NVIDIA lấy từ trường `usage` và số token Ollama lấy từ các bộ đếm của Ollama. Hai model có bộ tách token riêng, nên chênh lệch số token không phản ánh trực tiếp chi phí.

Ollama mất khoảng 55 giây để nạp model ở lượt đầu. Lượt 187 ms lặp cùng prompt khi model đã nạp. NVIDIA có độ trễ thấp hơn ở hai lượt đầu và cao hơn lượt Ollama đã làm nóng. Ba lượt trên một câu hỏi chưa đủ để kết luận về chất lượng tiếng Việt tổng thể hoặc độ trễ đầu cuối của chatbot.

## Kiểm chứng chatbot chạy từ Rider

Chạy `RentalManagement.MobileApi` trong Rider với profile `http` tại `http://localhost:5000`. Dùng tài khoản khách thuê demo gửi câu “Mấy giờ đóng cổng?” qua `POST /api/rag/ask`.

| Trường | Kết quả |
| --- | --- |
| `provider` | `NVIDIA:nvidia/nemotron-3.5-lightning-30b-a3b` |
| `cacheHit` | `false` |
| `isGrounded` | `true` |
| `latencyMs` | 12.752 ms |
| Câu trả lời | Giờ đóng cổng chính của Khu trọ An là 23h00 hàng ngày. |

Kết quả xác nhận backend do Rider khởi chạy gọi thành công Nemotron. Độ trễ là thời gian xử lý toàn luồng RAG do backend báo cáo. Lượt này không thu số token riêng.

## Kiểm chứng APK trên điện thoại vivo V2352A

APK debug được cài thủ công từ thư mục Tải xuống. Điện thoại kết nối ADB qua Wi-Fi và dùng `adb reverse tcp:5133 tcp:5133` để gọi backend Development với SQLite tạm.

- Đăng nhập bằng tài khoản khách thuê demo và vào đúng trang khách thuê có hợp đồng hiệu lực.
- Chủ trọ tạo hóa đơn mẫu qua API. Khách thuê mở chuông, bấm thông báo và vào đúng hóa đơn `INV-202612-001` của phòng 101. API xác nhận số chưa đọc về 0.
- Chatbot trên điện thoại trả giờ đóng cổng **23h00** và giờ mở cổng **05h00**, có trích dẫn. Giao diện ghi `NVIDIA:nvidia/nemotron-3.5-lightning-30b-a3b`, `Cache MISS` và 14.351 ms.
- Chủ trọ kết thúc hợp đồng mẫu qua API trong khi khách vẫn mở hóa đơn trên điện thoại. Cùng token nhận HTTP 403 ở thông báo, hợp đồng, hóa đơn, báo hỏng và lịch sử RAG. API hồ sơ báo `activeContract: false`. Sau khoảng chờ 32 giây, app đã tự về màn tìm phòng, ẩn chuông và các mục riêng tư. Phiên khách thuê vẫn giữ, với Hồ sơ và Đăng xuất còn hiển thị.
