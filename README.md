# SmartStay — Ứng dụng Mobile Quản lý Phòng trọ tích hợp Chatbot AI (Hybrid RAG)

> **Kiến trúc:** Flutter (Feature-First MVVM + `async/await`) · ASP.NET Core 8 Monolith (1 DB SQLite + FTS5) · Redis Cache · Hybrid RAG (Structure-Aware & Agentic Chunking + `bge-m3` + FTS5 RRF + Reranker + Multi-Provider LLM NVIDIA/Gemini/Ollama + AnswerVerifier)

## 1. Cấu trúc thư mục chuẩn (Monorepo)

```text
smartstay-mobile-rag/
├── docker-compose.yml                         # Khởi chạy nhanh Redis 7 (Cache embedding & câu trả lời RAG)
├── .gitignore                                 # Chặn commit *.db, secrets, ảnh upload & CCCD
├── README.md
│
├── backend/
│   ├── RentalManagement.Mobile.sln
│   ├── RentalManagement.MobileApi/            # ASP.NET Core 8 Web API (Monolith)
│   │   ├── Program.cs
│   │   ├── appsettings.json                   # Cấu hình mẫu (KHÔNG lưu API Key thật ở đây, dùng user-secrets)
│   │   ├── Common/                            # ApiResponse, BaseEntity, Constants, UserContext
│   │   ├── Middleware/                        # ApiExceptionMiddleware, ActiveContractMiddleware
│   │   ├── Data/                              # AppDbContext, AppDbSeeder, Migrations/
│   │   ├── Models/
│   │   │   ├── Entities/                      # User, Hostel, Landmark, RoomEntity, RoomImage, TenancyContract...
│   │   │   └── DTOs/                          # Request/Response DTOs theo từng module
│   │   ├── Services/                          # Logic nghiệp vụ (Auth, Email, FileStorage, Hostel, Room, Contract...)
│   │   ├── Rag/                               # Cụm Kho nội quy & Chatbot AI (tách riêng cho dễ benchmark)
│   │   │   ├── Data/                          # RagVectorStore (SQLite + FTS5 + Embedding BLOB)
│   │   │   ├── Models/                        # RagModels (Citation, AskResponse kèm latencyMs & cacheHit)
│   │   │   ├── Services/                      # Chunkers, AgenticChunker, HybridRetriever, Reranker, Dual LLM, RedisCache, Evaluation
│   │   │   └── Knowledge/                     # Tài liệu nội quy mẫu của các chủ trọ
│   │   ├── Controllers/                       # REST API endpoints (/api/auth, /api/hostels, /api/rag/...)
│   │   ├── Storage/
│   │   │   └── cccd/                          # Ảnh CCCD đặt NGOÀI wwwroot (chỉ tải qua API có [Authorize])
│   │   └── wwwroot/
│   │       └── uploads/
│   │           ├── rooms/                     # Ảnh phòng trọ công khai
│   │           └── maintenance/               # Ảnh báo hỏng thiết bị
│   └── RentalManagement.MobileApi.Tests/      # xUnit Test Project
│
├── mobile_app/                                # Flutter App (Feature-First MVVM)
│   ├── pubspec.yaml
│   ├── assets/
│   │   ├── images/
│   │   └── icons/
│   ├── lib/
│   │   ├── main.dart                          # Điểm khởi chạy & đăng ký MultiProvider
│   │   ├── app.dart                           # MaterialApp.router, Theme, GoRouter
│   │   ├── core/                              # Hạ tầng dùng chung
│   │   │   ├── config/                        # AppConfig (10.0.2.2 trên emulator / IP LAN trên máy thật)
│   │   │   ├── constants/                     # ApiEndpoints, AppConstants
│   │   │   ├── network/                       # ApiClient (Dio), AuthInterceptor, ApiResponse, ApiException
│   │   │   ├── services/                      # Phần cứng điện thoại: GPS, Camera, FilePicker, QR Saver, Voice, Launcher
│   │   │   ├── session/                       # SessionStore (token, role, activeContract)
│   │   │   ├── router/                        # GoRouter + Role Guard (Guest / Tenant / Landlord)
│   │   │   ├── theme/                         # AppTheme (Material 3)
│   │   │   ├── utils/                         # Formatters (VNĐ, ngày, SĐT, CCCD 12 số)
│   │   │   └── widgets/                       # Widget dùng chung (LoadingView, ErrorRetry, EmptyState, ZoomableImage)
│   │   └── features/                          # 10 module chức năng (mỗi module có đúng 5 lớp MVVM bên trong)
│   │       ├── auth/
│   │       ├── home/
│   │       ├── discovery/
│   │       ├── hostel_management/
│   │       ├── contracts/
│   │       ├── billing/
│   │       ├── maintenance/
│   │       ├── notifications/
│   │       ├── knowledge/
│   │       └── chat/
│   └── test/                                  # Widget & Unit Tests
```

## 2. Quy ước kiến trúc Flutter MVVM
Bên trong **mỗi** `mobile_app/lib/features/<feature>/`:
- `models/`: Class dữ liệu thuần (`fromJson` / `toJson`), **không** gọi API, **không** import Flutter UI.
- `repositories/`: Nơi duy nhất gọi `ApiClient` (Dio) hoặc `core/services/` rồi trả về `Model`.
- `viewmodels/`: Kế thừa `ChangeNotifier`, xử lý bất đồng bộ bằng `async/await`, quản lý state (`isLoading`, `errorMessage`, dữ liệu) và gọi `notifyListeners()`. **Không** giữ `BuildContext`.
- `views/`: Màn hình Flutter thuần hiển thị; lắng nghe ViewModel qua `context.watch` và gọi hành động qua `context.read`. **Không** gọi HTTP trực tiếp trong View.
- `widgets/`: Các widget con tách gọn dùng riêng cho feature đó.

## 3. Khởi chạy nhanh
```bash
# 1. Bật Redis Cache (tùy chọn khi phát triển RAG)
docker compose up -d

# 2. Chạy Backend API (.NET 8)
cd backend/RentalManagement.MobileApi
dotnet user-secrets init

# Cấu hình khóa API LLM (chế độ Llm:Provider=Auto tự ưu tiên: NVIDIA NIM -> Gemini -> Ollama local)
..\..\tools\Set-NvidiaApiKey.ps1
# Hoặc tùy chọn dùng Gemini:
dotnet user-secrets set "Gemini:ApiKey" "<YOUR_KEY>"

dotnet run

# 3. Chạy Flutter App (mặc định http://10.0.2.2:5000 cho Android Emulator)
cd mobile_app
flutter pub get
flutter run

# Hoặc chạy trên thiết bị thật qua mạng LAN:
flutter run --dart-define=API_BASE_URL=http://<LAN_IP>:5000
```

## Kiểm tra RAG với Ollama local

Khi Ollama đang chạy và đã có `bge-m3` cùng `qwen3:1.7b`, chạy `dotnet run --project tools/RagSmoke/RagSmoke.csproj` từ thư mục gốc. Lệnh nạp ba nội quy mẫu vào cơ sở dữ liệu tạm, kiểm tra truy xuất và rerank theo từng chủ trọ, rồi xóa dữ liệu tạm. Nếu embedding thất bại, kiểm tra RAM/VRAM trống và log Ollama; lần nạp model đầu có thể chậm.
