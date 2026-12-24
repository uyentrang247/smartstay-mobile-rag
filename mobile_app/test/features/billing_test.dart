import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/router/app_router.dart';
import 'package:rental_management_app/core/services/qr_saver_service.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/auth/repositories/auth_repository.dart';
import 'package:rental_management_app/features/auth/viewmodels/auth_viewmodel.dart';
import 'package:rental_management_app/features/billing/models/billing_models.dart';
import 'package:rental_management_app/features/billing/repositories/billing_repository.dart';
import 'package:rental_management_app/features/billing/viewmodels/invoice_detail_viewmodel.dart';
import 'package:rental_management_app/features/billing/viewmodels/invoice_list_viewmodel.dart';
import 'package:rental_management_app/features/billing/viewmodels/meter_reading_viewmodel.dart';
import 'package:rental_management_app/features/billing/views/invoice_detail_view.dart';

class _FakeBillingRepository implements BillingRepository {
  bool room101Recorded = false;
  bool invoicePaid = false;
  int markPaidCalls = 0;

  @override
  Future<List<BankOption>> getSupportedBanks() async => const [
        BankOption(code: 'MB', bin: '970422', name: 'MB Bank'),
        BankOption(code: 'VCB', bin: '970436', name: 'Vietcombank'),
      ];

  @override
  Future<LandlordBankAccount?> getMyBankAccount() async => LandlordBankAccount(
        landlordId: 1,
        bankCode: 'MB',
        bankBin: '970422',
        bankName: 'MB Bank',
        accountNumber: '0900000001',
        accountName: 'CHU TRO AN',
        updatedAt: DateTime(2026, 12, 1),
      );

  @override
  Future<LandlordBankAccount> saveMyBankAccount({
    required String bankCode,
    required String accountNumber,
    required String accountName,
  }) async =>
      LandlordBankAccount(
        landlordId: 1,
        bankCode: bankCode,
        bankBin: '970436',
        bankName: 'Vietcombank',
        accountNumber: accountNumber,
        accountName: accountName.toUpperCase(),
        updatedAt: DateTime(2026, 12, 20),
      );

  @override
  Future<List<MonthlyMeterItem>> getMonthlyMeters({
    required int year,
    required int month,
  }) async =>
      [
        MonthlyMeterItem(
          contractId: 1,
          roomId: 101,
          roomCode: '101',
          floor: 1,
          tenantName: 'Khách 1',
          tenantPhone: '0910000001',
          isRecorded: room101Recorded,
          oldElectricity: 100,
          newElectricity: room101Recorded ? 150 : null,
          oldWater: 10,
          newWater: room101Recorded ? 15 : null,
          roomRent: 1800000,
          electricityPrice: 3500,
          waterPrice: 15000,
          serviceFee: 50000,
          canEdit: true,
        ),
        const MonthlyMeterItem(
          contractId: 2,
          roomId: 102,
          roomCode: '102',
          floor: 1,
          tenantName: 'Khách 2',
          tenantPhone: '0910000002',
          isRecorded: false,
          oldElectricity: 200,
          oldWater: 20,
          roomRent: 2200000,
          electricityPrice: 3500,
          waterPrice: 15000,
          serviceFee: 50000,
          canEdit: true,
        ),
      ];

  @override
  Future<UpsertMeterResult> upsertMeterReading({
    required int contractId,
    required int year,
    required int month,
    required int newElectricity,
    required int newWater,
  }) async {
    if (contractId == 1) room101Recorded = true;
    return UpsertMeterResult(
      meterReadingId: 10,
      contractId: contractId,
      year: year,
      month: month,
      oldElectricity: 100,
      newElectricity: newElectricity,
      oldWater: 10,
      newWater: newWater,
      electricityUsage: newElectricity - 100,
      waterUsage: newWater - 10,
      estimatedTotal: 2100000,
      invoiceRecalculated: false,
    );
  }

  @override
  Future<List<InvoiceSummary>> getInvoices({
    int? year,
    int? month,
    String? status,
  }) async =>
      [
        InvoiceSummary(
          id: 99,
          contractId: 1,
          code: 'INV-202612-001',
          roomCode: '101',
          tenantName: 'Khách 1',
          year: 2026,
          month: 12,
          total: 2100000,
          status: invoicePaid ? 'PAID' : 'UNPAID',
          createdAt: DateTime(2026, 12, 5),
        ),
      ];

  @override
  Future<InvoiceDetail> getInvoiceDetail(int id) async => InvoiceDetail(
        id: id,
        contractId: 1,
        meterReadingId: 10,
        code: 'INV-202612-001',
        hostelName: 'Khu trọ An',
        roomCode: '101',
        floor: 1,
        tenantName: 'Khách 1',
        tenantPhone: '0910000001',
        year: 2026,
        month: 12,
        oldElectricity: 100,
        newElectricity: 150,
        electricityUsage: 50,
        electricityPrice: 3500,
        electricityAmount: 175000,
        oldWater: 10,
        newWater: 15,
        waterUsage: 5,
        waterPrice: 15000,
        waterAmount: 75000,
        roomRent: 1800000,
        serviceFee: 50000,
        total: 2100000,
        status: invoicePaid ? 'PAID' : 'UNPAID',
        paidAt: invoicePaid ? DateTime(2026, 12, 6) : null,
        createdAt: DateTime(2026, 12, 5),
        vietQr: const VietQrInfo(
          isConfigured: true,
          bankCode: 'MB',
          bankName: 'MB Bank',
          bankBin: '970422',
          accountNumber: '0900000001',
          accountName: 'CHU TRO AN',
          amount: 2100000,
          transferContent: 'INV-202612-001',
          qrPayload:
              '00020101021238540010A00000072701240006970422011009000000010208QRIBFTTA5303704540721000005802VN62180814INV-202612-0016304ABCD',
        ),
      );

  @override
  Future<InvoiceDetail> generateSingleInvoice({
    required int contractId,
    required int year,
    required int month,
  }) =>
      getInvoiceDetail(99);

  @override
  Future<BatchGenerateResult> generateBatchInvoices({
    required int year,
    required int month,
  }) async =>
      BatchGenerateResult(
        createdCount: 1,
        skippedAlreadyInvoiced: 0,
        skippedMissingMeter: 1,
        createdInvoices: await getInvoices(),
      );

  @override
  Future<InvoiceDetail> markInvoicePaid(int id) async {
    markPaidCalls++;
    invoicePaid = true;
    return getInvoiceDetail(id);
  }
}

class _FakeQrSaver implements QrSaverService {
  int savedCount = 0;
  int sharedCount = 0;

  @override
  Future<void> saveToGallery(Uint8List pngBytes, {required String fileName}) async {
    savedCount++;
  }

  @override
  Future<void> shareImage(
    Uint8List pngBytes, {
    required String fileName,
    String? text,
  }) async {
    sharedCount++;
  }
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
  test('MeterReadingViewModel lưu phòng 101 xong tự nhảy sang phòng 102', () async {
    final repo = _FakeBillingRepository();
    final vm = MeterReadingViewModel(repo, initialDate: DateTime(2026, 12));

    await vm.load();
    expect(vm.selectedItem?.roomCode, '101');

    final ok = await vm.saveCurrentReading(newElectricity: 150, newWater: 15);
    expect(ok, isTrue);
    expect(vm.selectedItem?.roomCode, '102');
  });

  test('InvoiceListViewModel xuất hàng loạt và cập nhật STK ngân hàng', () async {
    final repo = _FakeBillingRepository();
    final vm = InvoiceListViewModel(
      repo,
      isLandlord: true,
      initialDate: DateTime(2026, 12),
    );

    await vm.load();
    expect(vm.invoices.length, 1);
    expect(vm.bankAccount?.bankCode, 'MB');

    final batch = await vm.generateBatchForCurrentMonth();
    expect(batch?.createdCount, 1);

    final saved = await vm.saveBankAccount(
      bankCode: 'VCB',
      accountNumber: '1234567890',
      accountName: 'Nguyen Van A',
    );
    expect(saved, isTrue);
    expect(vm.bankAccount?.bankCode, 'VCB');
    expect(vm.bankAccount?.accountNumber, '1234567890');
  });

  test('InvoiceDetailViewModel xác nhận Đã thu chống gọi trùng', () async {
    final repo = _FakeBillingRepository();
    final vm = InvoiceDetailViewModel(repo, 99);

    await vm.load();
    expect(await vm.markPaid(), isTrue);
    expect(await vm.markPaid(), isFalse); // đã PAID nên không gọi lại
    expect(repo.markPaidCalls, 1);
  });

  testWidgets(
      'InvoiceDetailView hiển thị chi tiết điện nước, mã VietQR và phân quyền nút Đã thu',
      (tester) async {
    tester.view.physicalSize = const Size(480, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final repo = _FakeBillingRepository();
    final qrSaver = _FakeQrSaver();

    // 1. Vai trò Khách thuê: thấy mã VietQR + nút Copy/Lưu/Chia sẻ, KHÔNG thấy nút Xác nhận Đã thu
    final tenantSession = _TestSessionStore(
      testToken: 'tok',
      testRole: 'TENANT',
      testActiveContract: true,
    );
    await tester.pumpWidget(
      MultiProvider(
        key: UniqueKey(),
        providers: [
          ChangeNotifierProvider<SessionStore>.value(value: tenantSession),
          ChangeNotifierProvider(create: (_) => InvoiceDetailViewModel(repo, 99)),
        ],
        child: MaterialApp(home: InvoiceDetailView(qrSaver: qrSaver)),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.textContaining('INV-202612-001'), findsWidgets);
    expect(find.textContaining('2.100.000 đ'), findsWidgets);
    expect(find.text('Copy STK'), findsOneWidget);
    expect(find.text('Copy nội dung'), findsOneWidget);
    expect(find.text('Lưu ảnh QR'), findsOneWidget);
    expect(find.text('Chia sẻ QR'), findsOneWidget);
    expect(find.text('Xác nhận Đã thu'), findsNothing);

    // 2. Vai trò Chủ trọ: thấy nút Xác nhận Đã thu
    final landlordSession = _TestSessionStore(
      testToken: 'tok',
      testRole: 'LANDLORD',
    );
    await tester.pumpWidget(
      MultiProvider(
        key: UniqueKey(),
        providers: [
          ChangeNotifierProvider<SessionStore>.value(value: landlordSession),
          ChangeNotifierProvider(create: (_) => InvoiceDetailViewModel(repo, 99)),
        ],
        child: MaterialApp(home: InvoiceDetailView(qrSaver: qrSaver)),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Xác nhận Đã thu'), findsOneWidget);
  });
  

  testWidgets('Route /billing khóa chặt theo vai trò Guest / Tenant / Landlord',
      (tester) async {
    Future<String> resolveRoute(SessionStore session, String target) async {
      final router = createAppRouter(session);
      await tester.pumpWidget(
        MultiProvider(
          key: UniqueKey(),
          providers: [
            ChangeNotifierProvider<SessionStore>.value(value: session),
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

    // Guest -> /login
    expect(await resolveRoute(_TestSessionStore(), '/billing/invoices'), '/login');
    expect(await resolveRoute(_TestSessionStore(), '/billing/meters'), '/login');

    // Tenant hết HĐ -> /
    final endedTenant = _TestSessionStore(
      testToken: 'tok',
      testRole: 'TENANT',
      testActiveContract: false,
    );
    expect(await resolveRoute(endedTenant, '/billing/invoices'), '/');

    // Tenant còn HĐ -> không được vào /billing/meters (chỉ Landlord)
    final activeTenant = _TestSessionStore(
      testToken: 'tok',
      testRole: 'TENANT',
      testActiveContract: true,
    );
    expect(await resolveRoute(activeTenant, '/billing/meters'), '/');

    // Landlord -> vào được /billing/meters
    final landlord = _TestSessionStore(
      testToken: 'tok',
      testRole: 'LANDLORD',
    );
    expect(await resolveRoute(landlord, '/billing/meters'), '/billing/meters');

    await tester.pumpWidget(const SizedBox());
    await tester.pump(const Duration(minutes: 2));
  });
}