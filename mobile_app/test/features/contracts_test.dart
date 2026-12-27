import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/router/app_router.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/services/media_service.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/contracts/models/contract.dart';
import 'package:rental_management_app/features/contracts/models/contract_rules.dart';
import 'package:rental_management_app/features/contracts/repositories/contract_repository.dart';
import 'package:rental_management_app/features/contracts/viewmodels/contract_detail_viewmodel.dart';
import 'package:rental_management_app/features/contracts/viewmodels/create_contract_viewmodel.dart';
import 'package:rental_management_app/features/contracts/views/contract_detail_view.dart';
import 'package:rental_management_app/features/contracts/views/create_contract_view.dart';

/// Trả lời giả cho Dio theo "METHOD /đường-dẫn" và ghi lại các request đã gửi.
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

ContractRepository repositoryWith(FakeApi api) {
  final client = ApiClient(SessionStore());
  client.dio.httpClientAdapter = api;
  return ContractRepository(client);
}

Map<String, dynamic> detailJson({int capacity = 2, List<Map<String, dynamic>> members = const []}) => {
  'id': 7, 'roomId': 1, 'roomCode': '102', 'floor': 1, 'capacity': capacity, 'hostelName': 'Khu trọ An', //
  'tenantName': 'Nguyễn Văn Khách', 'tenantPhone': '0987654321', 'tenantEmail': 'khach@test.vn',
  'citizenId': '079200000001', 'hasFrontImage': true, 'hasBackImage': true,
  'startDate': '2027-01-01T00:00:00', 'endDate': '2027-07-01T00:00:00', 'rent': 2200000.0, 'deposit': 2200000.0,
  'initialElectricity': 120, 'initialWater': 15, 'status': 'ACTIVE', 'members': members,
};

const memberJson = {
  'id': 3, 'fullName': 'Trần Thị Ghép', 'citizenId': '079200000002', 'phone': '', //
  'hasFrontImage': false, 'hasBackImage': false,
};

Widget landlordApp(Widget child) => ChangeNotifierProvider(
  create: (_) => SessionStore()..role = 'LANDLORD',
  child: MaterialApp(home: child),
);

void main() {
  test('Quy tắc nhập liệu khớp với Backend', () {
    expect(validateName('Nguyễn Thị Ánh'), isNull);
    expect(validateName('12345'), isNotNull);
    expect(validateName('A'), isNotNull);
    expect(validatePhone('0987654321'), isNull);
    expect(validatePhone('987654321'), isNotNull);
    expect(validatePhone('09876543210'), isNotNull);
    expect(validateOptionalPhone(''), isNull);
    expect(validateCitizenId('079200000001'), isNull);
    expect(validateCitizenId('07920000000a'), isNotNull);
    expect(validateEmail(''), isNotNull);
    expect(validateEmail('khach@test.vn'), isNull);
    expect(validateDuration('61'), isNotNull);
    expect(validateRent('0'), isNotNull);
    expect(formatMoney(1800000), '1.800.000 đ');
    expect(formatMoney(500), '500 đ');
  });

  test('Chỉ HĐ đang hiệu lực đã qua ngày kết thúc mới là quá hạn', () {
    ContractSummary contract(int days, String status) => ContractSummary(
      id: 1, roomCode: '101', tenantName: 'A', tenantPhone: '', startDate: DateTime(2020), //
      endDate: DateTime.now().add(Duration(days: days)), rent: 1, status: status,
    );
    expect(contract(-1, 'ACTIVE').isOverdue, isTrue);
    expect(contract(0, 'ACTIVE').isOverdue, isFalse);
    expect(contract(-1, 'ENDED').isOverdue, isFalse);
  });

  test('Kết thúc HĐ còn nợ trả về cảnh báo, không coi là lỗi', () async {
    final api = FakeApi(
      (request) => request.path.endsWith('/end')
          ? (409, {'success': false, 'message': 'Còn nợ', 'data': {'ended': false, 'unpaidCount': 2, 'unpaidTotal': 5000000.0}})
          : (200, {'data': detailJson()}),
    );
    final model = ContractDetailViewModel(repositoryWith(api), MediaService(), 7);
    final warning = await model.end();
    expect(warning?.count, 2);
    expect(warning?.total, 5000000);
    expect(model.actionError, isNull);
  });

  test('Thông báo lỗi của Backend được chuyển nguyên văn cho màn hình', () async {
    final api = FakeApi((_) => (409, {'success': false, 'message': 'Phòng chỉ chứa tối đa 2 người.', 'data': null}));
    final model = ContractDetailViewModel(repositoryWith(api), MediaService(), 7);
    expect(await model.addMember(fullName: 'A B', citizenId: '079200000002', phone: ''), isFalse);
    expect(model.actionError, 'Phòng chỉ chứa tối đa 2 người.');
    expect(model.isSaving, isFalse);
  });

  test('Thiếu ảnh CCCD thì không gọi API tạo hợp đồng', () async {
    final api = FakeApi(
      (_) => (200, {
        'data': [
          {'id': 1, 'code': '102', 'floor': 1, 'capacity': 3, 'rent': 2200000.0, 'deposit': 2200000.0},
        ],
      }),
    );
    final model = CreateContractViewModel(repositoryWith(api), MediaService());
    await model.loadRooms();
    model.selectRoom(model.rooms.single);
    final result = await model.submit(
      fullName: 'A B', phone: '0987654321', email: 'a@test.vn', citizenId: '079200000001', //
      durationMonths: 6, rent: 1, deposit: 0, initialElectricity: 0, initialWater: 0,
    );
    expect(result, isNull);
    expect(model.submitError, contains('CCCD'));
    expect(api.requests.where((request) => request.method == 'POST'), isEmpty);
  });

  testWidgets('Route hợp đồng chặn người chưa có quyền', (tester) async {
    Future<String> open(String path, {String? token, String? role, bool active = false}) async {
      final session = SessionStore()
        ..token = token
        ..role = role
        ..activeContract = active;
      final router = createAppRouter(session);
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          key: UniqueKey(),
          value: session,
          child: MaterialApp.router(routerConfig: router),
        ),
      );
      router.go(path);
      await tester.pump();
      await tester.pump();
      return router.state.matchedLocation;
    }

    expect(await open('/contracts', token: 't', role: 'TENANT'), '/');
    expect(await open('/contracts/new', token: 't', role: 'TENANT', active: true), '/contracts');
    expect(await open('/contracts/new', token: 't', role: 'LANDLORD'), '/contracts/new');
    // Đóng màn hình và chờ hết timeout của request giả.
    await tester.pumpWidget(const SizedBox());
    await tester.pump(const Duration(minutes: 2));
  });

  testWidgets('Màn tạo hợp đồng báo lỗi từng ô trên màn hình nhỏ', (tester) async {
    tester.view.physicalSize = const Size(320, 640);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final api = FakeApi(
      (_) => (200, {
        'data': [
          {'id': 1, 'code': '102', 'floor': 1, 'capacity': 3, 'rent': 2200000.0, 'deposit': 2200000.0},
        ],
      }),
    );
    await tester.pumpWidget(
      landlordApp(
        ChangeNotifierProvider(
          create: (_) => CreateContractViewModel(repositoryWith(api), MediaService()),
          child: const CreateContractView(),
        ),
      ),
    );
    await tester.pumpAndSettle();
    final submit = find.widgetWithText(FilledButton, 'Tạo hợp đồng');
    await tester.ensureVisible(submit);
    await tester.tap(submit);
    await tester.pumpAndSettle();
    expect(find.text('Vui lòng chọn phòng.'), findsOneWidget);
    expect(find.text('CCCD phải gồm đúng 12 số.'), findsOneWidget);
    expect(find.text('Email không hợp lệ.'), findsOneWidget);
  });

  testWidgets('Phòng đủ người thì khóa nút thêm người ở ghép', (tester) async {
    tester.view.physicalSize = const Size(320, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final api = FakeApi((_) => (200, {'data': detailJson(members: [memberJson])}));
    await tester.pumpWidget(
      landlordApp(
        ChangeNotifierProvider(
          create: (_) => ContractDetailViewModel(repositoryWith(api), MediaService(), 7),
          child: const ContractDetailView(),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Người ở ghép (2/2 người)'), findsOneWidget);
    expect(find.text('Trần Thị Ghép'), findsOneWidget);
    expect(find.text('Phòng đã đủ người'), findsOneWidget);
  });
}
