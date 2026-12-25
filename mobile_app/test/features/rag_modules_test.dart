import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/router/app_router.dart';
import 'package:rental_management_app/core/services/file_picker_service.dart';
import 'package:rental_management_app/core/services/voice_service.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/auth/repositories/auth_repository.dart';
import 'package:rental_management_app/features/auth/viewmodels/auth_viewmodel.dart';
import 'package:rental_management_app/features/chat/models/chat_models.dart';
import 'package:rental_management_app/features/chat/repositories/chat_repository.dart';
import 'package:rental_management_app/features/chat/viewmodels/chat_viewmodel.dart';
import 'package:rental_management_app/features/chat/views/chat_view.dart';
import 'package:rental_management_app/features/knowledge/models/knowledge_models.dart';
import 'package:rental_management_app/features/knowledge/repositories/knowledge_repository.dart';
import 'package:rental_management_app/features/knowledge/viewmodels/knowledge_viewmodel.dart';
import 'package:rental_management_app/features/knowledge/views/knowledge_view.dart';

class _FakeChatRepository implements ChatRepository {
  final List<ChatTurn> _history = [];
  bool cleared = false;
  String? lastQuestion;
  bool usedGuestEndpoint = false;

  @override
  Future<AskResponse> ask({
    required String question,
    String? previousQuestion,
  }) async {
    lastQuestion = question;
    usedGuestEndpoint = false;
    return const AskResponse(
      answer: 'Cổng nhà trọ đóng lúc 23h00.',
      intent: 'PolicyQa',
      isGrounded: true,
      cacheHit: true,
      latencyMs: 18,
      provider: 'Gemini:flash-lite',
      policyVersion: 'v1-1-1',
      citations: [
        RagCitation(
          documentId: 1,
          documentTitle: 'Nội quy Ánh Dương',
          version: 1,
          headingPath: 'Điều 1: Giờ đóng cổng',
          excerpt: 'Giờ đóng cổng là 23h00 hàng ngày.',
          score: 0.92,
        ),
      ],
      suggestedFollowUps: ['Giá điện nước?'],
    );
  }

  @override
  Future<AskResponse> askGuest({
    required String question,
    String? previousQuestion,
  }) async {
    lastQuestion = question;
    usedGuestEndpoint = true;
    return const AskResponse(
      answer: 'Khu trọ An còn phòng 102 giá 2.200.000 đ/tháng.',
      intent: 'GuestConsult',
      isGrounded: true,
      cacheHit: false,
      latencyMs: 25,
      provider: 'Nvidia',
      policyVersion: 'guest-public',
      citations: [],
      suggestedFollowUps: ['Giá điện nước các khu trọ thế nào?'],
    );
  }

  @override
  Future<void> clearHistory() async {
    cleared = true;
    _history.clear();
  }

  @override
  Future<List<ChatTurn>> getHistory({int limit = 30}) async =>
      List.unmodifiable(_history);
}

class _DeniedVoiceService implements VoiceService {
  @override
  bool get isListening => false;

  @override
  Future<bool> startListening({
    required void Function(String text) onResult,
    required void Function(String message) onError,
    void Function()? onDone,
  }) async {
    onError(
      'Thiết bị chưa cấp quyền microphone. Bạn vẫn có thể gõ chữ bình thường.',
    );
    return false;
  }

  @override
  Future<void> stopListening() async {}
}

class _FakeKnowledgeRepository implements KnowledgeRepository {
  final List<KnowledgeDocument> docs = [
    KnowledgeDocument(
      id: 10,
      landlordId: 1,
      title: 'Nội quy nhà trọ 2026',
      category: 'NOI_QUY',
      sourceFileName: 'noi-quy.docx',
      chunkStrategy: 'StructureAware',
      version: 2,
      status: 'ACTIVE',
      chunkCount: 4,
      createdAt: DateTime(2026, 12, 1),
    ),
  ];

  final List<UnansweredQuestion> unanswered = [
    UnansweredQuestion(
      id: 1,
      question: 'Có chỗ sạc xe điện không?',
      reason: 'Không tìm thấy đoạn nội quy phù hợp.',
      createdAt: DateTime(2026, 12, 2),
    ),
  ];

  String? lastStrategy;

  @override
  Future<void> deleteDocument(int id) async {
    docs.removeWhere((d) => d.id == id);
  }

  @override
  Future<KnowledgeDocumentDetail> getDocumentDetail(int id) async =>
      KnowledgeDocumentDetail(
        id: id,
        title: 'Nội quy nhà trọ 2026',
        category: 'NOI_QUY',
        sourceFileName: 'noi-quy.docx',
        chunkStrategy: 'StructureAware',
        version: 2,
        status: 'ACTIVE',
        rawContent: '# Điều 1\nCổng đóng lúc 23h00.',
        chunkCount: 1,
        createdAt: DateTime(2026, 12, 1),
        chunks: const [
          ChunkPreview(
            id: 1,
            chunkIndex: 0,
            headingPath: 'Điều 1: Giờ đóng cổng',
            content: 'Cổng đóng lúc 23h00 hàng ngày.',
            tokenEstimate: 14,
            embeddingModel: 'bge-m3',
            embeddingDimension: 1024,
            isActive: true,
          ),
        ],
      );

  @override
  Future<KnowledgeStats> getStats() async => KnowledgeStats(
        activeDocuments: docs.length,
        archivedDocuments: 1,
        activeChunks: 4,
        embeddedChunks: 4,
        configuredEmbeddingModel: 'bge-m3',
      );

  @override
  Future<List<UnansweredQuestion>> getUnanswered({int limit = 50}) async =>
      List.unmodifiable(unanswered);

  @override
  Future<KnowledgeDocument> ingestText({
    required String title,
    required String content,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  }) async {
    lastStrategy = chunkStrategy;
    final created = KnowledgeDocument(
      id: 11,
      landlordId: 1,
      title: title,
      category: category,
      sourceFileName: 'manual-input.md',
      chunkStrategy: chunkStrategy,
      version: 1,
      status: 'ACTIVE',
      chunkCount: 1,
      createdAt: DateTime(2026, 12, 20),
    );
    docs.add(created);
    return created;
  }

  @override
  Future<List<KnowledgeDocument>> listDocuments({
    bool includeArchived = false,
  }) async =>
      List.unmodifiable(docs);

  @override
  Future<KnowledgeDocument> uploadFile({
    required PickedKnowledgeFile file,
    String? title,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  }) async {
    lastStrategy = chunkStrategy;
    return ingestText(
      title: title ?? file.fileName,
      content: 'uploaded',
      category: category,
      chunkStrategy: chunkStrategy,
    );
  }
}

class _FakeFilePicker implements KnowledgeFilePicker {
  @override
  Future<PickedKnowledgeFile?> pickDocument() async => null;
}

class _TestSessionStore extends SessionStore {
  _TestSessionStore({
    this.testToken,
    this.testRole,
    this.testActiveContract = false,
  });

  final String? testToken;
  final String? testRole;
  final bool testActiveContract;

  @override
  bool get ready => true;

  @override
  bool get isLoggedIn => testToken != null;

  @override
  String? get token => testToken;

  @override
  String? get role => testRole;

  @override
  bool get activeContract => testActiveContract;
}

void main() {
  testWidgets(
      'ChatView gửi câu hỏi, hiện Redis HIT/ms, mở nguồn trích dẫn và xử lý từ chối micro',
      (tester) async {
    final repo = _FakeChatRepository();
    final vm = ChatViewModel(repo, _DeniedVoiceService());

    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: vm,
        child: const MaterialApp(home: ChatView()),
      ),
    );
    await tester.pumpAndSettle();

    // Bấm micro khi bị từ chối quyền -> hiện banner nhẹ, không crash
    await tester.tap(find.byIcon(Icons.mic_none));
    await tester.pumpAndSettle();
    expect(find.textContaining('chưa cấp quyền microphone'), findsOneWidget);

    // Gõ chữ gửi câu hỏi vẫn chạy bình thường
    await tester.enterText(find.byType(TextField), 'Mấy giờ đóng cổng?');
    await tester.tap(find.byIcon(Icons.send_rounded));
    await tester.pumpAndSettle();

    expect(repo.lastQuestion, 'Mấy giờ đóng cổng?');
    expect(find.text('Cổng nhà trọ đóng lúc 23h00.'), findsOneWidget);
    expect(find.text('18ms'), findsOneWidget);
    expect(find.text('Redis HIT'), findsOneWidget);
    expect(find.byIcon(Icons.copy_rounded), findsOneWidget);

    // Mở nguồn trích dẫn
    await tester.tap(find.text('Nguồn trích dẫn (1)'));
    await tester.pumpAndSettle();
    expect(find.textContaining('Nội quy Ánh Dương (v1)'), findsOneWidget);

    // Nút cuộc trò chuyện mới xóa sạch lịch sử
    await tester.tap(find.byIcon(Icons.add_comment_outlined));
    await tester.pumpAndSettle();
    expect(repo.cleared, isTrue);
    expect(find.text('Hỏi đáp nội quy khu trọ'), findsOneWidget);
  });

  testWidgets(
      'KnowledgeView tải danh sách, chuyển Agentic chunking, xem câu chưa trả lời và xóa tài liệu',
      (tester) async {
    final repo = _FakeKnowledgeRepository();
    final vm = KnowledgeViewModel(repo, _FakeFilePicker());

    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: vm,
        child: const MaterialApp(home: KnowledgeView()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Nội quy nhà trọ 2026'), findsOneWidget);

    // Bấm vào tài liệu mở chi tiết & xem trước các chunk đã cắt
    await tester.tap(find.text('Nội quy nhà trọ 2026'));
    await tester.pumpAndSettle();
    expect(find.text('Chunk #1'), findsOneWidget);
    expect(find.text('Điều 1: Giờ đóng cổng'), findsOneWidget);
    await tester.tap(find.byIcon(Icons.close));
    await tester.pumpAndSettle();

    // Chọn kiểu Agentic
    await tester.tap(find.text('Agentic'));
    await tester.pumpAndSettle();
    expect(vm.selectedStrategy, 'Agentic');

    // Chuyển sang tab Câu chưa trả lời
    await tester.tap(find.text('Câu chưa trả lời'));
    await tester.pumpAndSettle();
    expect(find.text('Có chỗ sạc xe điện không?'), findsOneWidget);

    // Quay lại tab Kho nội quy và xóa tài liệu
    await tester.tap(find.widgetWithText(Tab, 'Kho nội quy'));
    await tester.pumpAndSettle();
    await tester.tap(find.byIcon(Icons.delete_outline));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Xóa'));
    await tester.pumpAndSettle();

    expect(repo.docs, isEmpty);
    expect(find.text('Nội quy nhà trọ 2026'), findsNothing);
  });

  testWidgets('Route /chat và /knowledge khóa chặt theo đúng vai trò',
      (tester) async {
    Future<String> resolveRoute(SessionStore session, String target) async {
      final router = createAppRouter(session);
      await tester.pumpWidget(
        MultiProvider(
          key: UniqueKey(),
          providers: [
            ChangeNotifierProvider.value(value: session),
            ChangeNotifierProvider(
              create: (_) => AuthViewModel(
                AuthRepository(ApiClient(session)),
                session,
              ),
            ),
          ],
          child: MaterialApp.router(routerConfig: router),
        ),
      );
      router.go(target);
      await tester.pump();
      await tester.pump();
      final loc = router.routerDelegate.currentConfiguration.uri.toString();
      router.dispose();
      return loc;
    }

    // Guest bị đá về /login
    expect(await resolveRoute(_TestSessionStore(), '/chat'), '/login');
    expect(await resolveRoute(_TestSessionStore(), '/knowledge'), '/login');

    // Tenant đã hết HĐ bị chặn về /
    final endedTenant = _TestSessionStore(
        testToken: 'tok', testRole: 'TENANT', testActiveContract: false);
    expect(await resolveRoute(endedTenant, '/chat'), '/');
    expect(await resolveRoute(endedTenant, '/knowledge'), '/');

    // Tenant có HĐ ACTIVE bị chặn khỏi /knowledge
    final activeTenant = _TestSessionStore(
        testToken: 'tok', testRole: 'TENANT', testActiveContract: true);
    expect(await resolveRoute(activeTenant, '/knowledge'), '/');

    // Landlord bị chặn khỏi /chat
    final landlord = _TestSessionStore(
        testToken: 'tok', testRole: 'LANDLORD', testActiveContract: false);
    expect(await resolveRoute(landlord, '/chat'), '/');

    // Dọn pending timer của request HTTP giả sau khi redirect về /
    await tester.pumpWidget(const SizedBox());
    await tester.pump(const Duration(minutes: 2));
  });
}
