import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/services/media_service.dart';
import 'package:rental_management_app/core/session/contract_status_sync.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/maintenance/maintenance_routes.dart';
import 'package:rental_management_app/features/maintenance/models/maintenance.dart';
import 'package:rental_management_app/features/maintenance/repositories/maintenance_repository.dart';
import 'package:rental_management_app/features/maintenance/viewmodels/create_maintenance_viewmodel.dart';
import 'package:rental_management_app/features/maintenance/viewmodels/maintenance_detail_viewmodel.dart';
import 'package:rental_management_app/features/maintenance/views/create_maintenance_view.dart';
import 'package:rental_management_app/features/maintenance/views/maintenance_detail_view.dart';

class FakeApi implements HttpClientAdapter {
  FakeApi(this.reply);
  final (int, Object?) Function(RequestOptions request) reply;
  final requests = <RequestOptions>[];

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<Uint8List>? body, Future<void>? cancel) async {
    requests.add(options);
    final (status, data) = reply(options);
    return ResponseBody.fromString(
      jsonEncode(data),
      status,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

MaintenanceRepository repositoryWith(FakeApi api) {
  final client = ApiClient(SessionStore());
  client.dio.httpClientAdapter = api;
  return MaintenanceRepository(client);
}

Map<String, dynamic> detailJson(String status) => {
  'id': 5, 'roomCode': '101', 'tenantName': 'Khách A', 'tenantPhone': '0910000001', 'category': 'WATER', //
  'description': 'Vòi nước bị rò', 'status': status, 'resolutionNote': null,
  'createdAt': '2027-01-01T03:00:00Z', 'updatedAt': null, 'imageIds': <int>[],
};

final image = PickedImage(
  name: 'a.png',
  bytes: base64Decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=='),
);

SessionStore tenant() => SessionStore()
  ..token = 't'
  ..role = 'TENANT'
  ..activeContract = true;

void main() {
  setUp(() => FlutterSecureStorage.setMockInitialValues({}));

  test('Tối đa 3 ảnh và gửi đủ cả 3 ảnh lên Backend', () async {
    final api = FakeApi((_) => (201, {'data': {'id': 5}}));
    final model = CreateMaintenanceViewModel(repositoryWith(api), MediaService());
    for (var i = 0; i < 4; i++) {
      model.addImage(image);
    }
    expect(model.images.length, 3);
    expect(model.canAddImage, isFalse);

    final results = await Future.wait([
      model.submit(category: 'WATER', description: 'Vòi nước bị rò'),
      model.submit(category: 'WATER', description: 'Vòi nước bị rò'),
    ]);
    expect(results, [true, false]);
    expect(api.requests.length, 1);
    final form = api.requests.single.data as FormData;
    expect(form.files.map((x) => x.key), ['images', 'images', 'images']);
  });

  test('Kiểm tra mô tả và ghi chú', () {
    expect(validateDescription('  abc '), isNotNull);
    expect(validateDescription('Hỏng đèn'), isNull);
    expect(validateDescription('a' * 1001), isNotNull);
    expect(validateResolution(' '), isNotNull);
  });

  testWidgets('Đủ 3 ảnh thì ẩn nút thêm; thiếu loại hỏng thì không gửi', (tester) async {
    final api = FakeApi((_) => (201, {'data': {'id': 5}}));
    final model = CreateMaintenanceViewModel(repositoryWith(api), MediaService());
    await tester.pumpWidget(
      ChangeNotifierProvider.value(value: model, child: const MaterialApp(home: CreateMaintenanceView())),
    );
    expect(find.text('Thêm ảnh'), findsOneWidget);
    for (var i = 0; i < 3; i++) {
      model.addImage(image);
    }
    await tester.pump();
    expect(find.text('Thêm ảnh'), findsNothing);
    await tester.ensureVisible(find.text('Gửi cho chủ trọ'));
    await tester.tap(find.text('Gửi cho chủ trọ'));
    await tester.pump();
    expect(find.text('Vui lòng chọn loại hỏng hóc.'), findsOneWidget);
    expect(api.requests, isEmpty);
  });

  testWidgets('Nút trên phiếu đúng theo vai trò và trạng thái', (tester) async {
    Future<void> open(String role, String status) async {
      await tester.pumpWidget(
        MultiProvider(
          key: UniqueKey(),
          providers: [
            ChangeNotifierProvider(create: (_) => SessionStore()..role = role),
            ChangeNotifierProvider(
              create: (_) => MaintenanceDetailViewModel(repositoryWith(FakeApi((_) => (200, {'data': detailJson(status)}))), 5),
            ),
          ],
          child: const MaterialApp(home: MaintenanceDetailView()),
        ),
      );
      await tester.pumpAndSettle();
    }

    int count(String text) => find.text(text).evaluate().length;
    for (final (role, status, expected) in [
      ('TENANT', 'PENDING', 'Hủy phiếu'),
      ('TENANT', 'IN_PROGRESS', null),
      ('LANDLORD', 'PENDING', 'Tiếp nhận'),
      ('LANDLORD', 'CANCELLED', null),
    ]) {
      await open(role, status);
      for (final button in ['Hủy phiếu', 'Tiếp nhận']) {
        expect(count(button), button == expected ? 1 : 0, reason: '$role $status $button');
      }
    }
    await open('LANDLORD', 'IN_PROGRESS');
    expect(find.widgetWithText(FilledButton, 'Hoàn tất'), findsOneWidget);
  });

  test('403 vì hết hợp đồng thì phiên đổi sang không còn HĐ, không bị đăng xuất', () async {
    final session = tenant();
    final client = ApiClient(session);
    client.dio.httpClientAdapter = FakeApi(
      (request) => request.path == '/api/auth/me'
          ? (200, {'data': {'activeContract': false}})
          : (403, {'message': 'Hợp đồng đã kết thúc'}),
    );
    await expectLater(MaintenanceRepository(client).getTickets(null), throwsA(isA<MaintenanceException>()));
    await pumpEventQueue();
    expect(session.activeContract, isFalse);
    expect(session.isLoggedIn, isTrue);
  });

  test('403 vì lý do khác thì vẫn giữ các mục của khách', () async {
    final session = tenant();
    final client = ApiClient(session);
    client.dio.httpClientAdapter = FakeApi(
      (request) => request.path == '/api/auth/me' ? (200, {'data': {'activeContract': true}}) : (403, {'message': 'x'}),
    );
    await expectLater(MaintenanceRepository(client).getDetail(1), throwsA(isA<MaintenanceException>()));
    await pumpEventQueue();
    expect(session.activeContract, isTrue);
  });

  testWidgets('Khách hết HĐ bị đưa về trang chủ khi mở báo hỏng', (tester) async {
    final session = tenant()..activeContract = false;
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: session,
        child: MaterialApp.router(
          routerConfig: GoRouter(
            initialLocation: '/maintenance/new',
            routes: [GoRoute(path: '/', builder: (_, _) => const Text('Trang chủ')), ...maintenanceRoutes],
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Trang chủ'), findsOneWidget);
  });

  testWidgets('Khách đang ở màn hình bất kỳ mà hết HĐ thì tự về trang chủ', (tester) async {
    final session = tenant();
    final router = GoRouter(
      routes: [
        GoRoute(path: '/', builder: (_, _) => const Text('Trang chủ')),
        GoRoute(path: '/rieng-tu', builder: (_, _) => const Text('Dữ liệu cũ')),
      ],
    );
    var active = true;
    final api = FakeApi((_) => (200, {'data': {'activeContract': active}}));
    final client = ApiClient(session)..dio.httpClientAdapter = api;
    final watcher = ContractStatusWatcher(session, client.dio, onContractEnded: () => router.go('/'));
    await tester.pumpWidget(MaterialApp.router(routerConfig: router));
    router.push('/rieng-tu');
    await tester.pumpAndSettle();
    await tester.pump(ContractStatusWatcher.interval);
    await tester.pumpAndSettle();
    expect(find.text('Dữ liệu cũ'), findsOneWidget);

    active = false;
    await tester.pump(ContractStatusWatcher.interval);
    await tester.pumpAndSettle();
    expect(session.activeContract, isFalse);
    expect(find.text('Trang chủ'), findsOneWidget);
    expect(router.canPop(), isFalse);
    watcher.dispose();
  });

  test('Chủ trọ và khách vãng lai không bị hỏi trạng thái hợp đồng', () async {
    final api = FakeApi((_) => (200, {'data': {'activeContract': false}}));
    for (final session in [SessionStore(), tenant()..role = 'LANDLORD']) {
      final client = ApiClient(session)..dio.httpClientAdapter = api;
      await refreshContractStatus(session, client.dio);
    }
    expect(api.requests, isEmpty);
  });
}
