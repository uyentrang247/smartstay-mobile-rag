import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

import 'package:rental_management_app/features/billing/models/billing_models.dart';
import 'package:rental_management_app/features/billing/repositories/billing_repository.dart';
import 'package:rental_management_app/features/billing/viewmodels/invoice_detail_viewmodel.dart';
import 'package:rental_management_app/features/billing/viewmodels/meter_reading_viewmodel.dart';
import 'package:rental_management_app/features/billing/views/meter_reading_view.dart';

class _FakeBillingRepository implements BillingRepository {
  List<MonthlyMeterItem> meterItems = const [];
  InvoiceDetail? detail;
  int markPaidCallCount = 0;

  @override
  Future<List<MonthlyMeterItem>> getMonthlyMeters({
    required int year,
    required int month,
  }) async =>
      meterItems;

  @override
  Future<UpsertMeterResult> upsertMeterReading({
    required int contractId,
    required int year,
    required int month,
    required int newElectricity,
    required int newWater,
  }) async {
    meterItems = meterItems.map((item) {
      if (item.contractId != contractId) return item;
      return MonthlyMeterItem(
        contractId: item.contractId,
        roomId: item.roomId,
        roomCode: item.roomCode,
        floor: item.floor,
        tenantName: item.tenantName,
        tenantPhone: item.tenantPhone,
        meterReadingId: 99,
        isRecorded: true,
        oldElectricity: item.oldElectricity,
        newElectricity: newElectricity,
        oldWater: item.oldWater,
        newWater: newWater,
        roomRent: item.roomRent,
        electricityPrice: item.electricityPrice,
        waterPrice: item.waterPrice,
        serviceFee: item.serviceFee,
        invoiceId: item.invoiceId,
        invoiceCode: item.invoiceCode,
        invoiceStatus: item.invoiceStatus,
        invoiceTotal: 2420000,
        canEdit: item.canEdit,
        editLockReason: item.editLockReason,
      );
    }).toList();

    return UpsertMeterResult(
      meterReadingId: 99,
      contractId: contractId,
      year: year,
      month: month,
      oldElectricity: 0,
      newElectricity: newElectricity,
      oldWater: 0,
      newWater: newWater,
      electricityUsage: newElectricity,
      waterUsage: newWater,
      estimatedTotal: 2420000,
      invoiceRecalculated: true,
      updatedInvoiceId: 10,
      updatedInvoiceTotal: 2420000,
    );
  }

  @override
  Future<InvoiceDetail> getInvoiceDetail(int id) async => detail!;

  @override
  Future<InvoiceDetail> markInvoicePaid(int id) async {
    markPaidCallCount++;
    final d = detail!;
    detail = InvoiceDetail(
      id: d.id,
      contractId: d.contractId,
      meterReadingId: d.meterReadingId,
      code: d.code,
      hostelName: d.hostelName,
      roomCode: d.roomCode,
      floor: d.floor,
      tenantName: d.tenantName,
      tenantPhone: d.tenantPhone,
      year: d.year,
      month: d.month,
      oldElectricity: d.oldElectricity,
      newElectricity: d.newElectricity,
      electricityUsage: d.electricityUsage,
      electricityPrice: d.electricityPrice,
      electricityAmount: d.electricityAmount,
      oldWater: d.oldWater,
      newWater: d.newWater,
      waterUsage: d.waterUsage,
      waterPrice: d.waterPrice,
      waterAmount: d.waterAmount,
      roomRent: d.roomRent,
      serviceFee: d.serviceFee,
      total: d.total,
      status: 'PAID',
      paidAt: DateTime(2026, 3, 25),
      createdAt: d.createdAt,
      vietQr: d.vietQr,
    );
    return detail!;
  }

  @override
  Future<List<BankOption>> getSupportedBanks() async => const [];

  @override
  Future<LandlordBankAccount?> getMyBankAccount() async => null;

  @override
  Future<LandlordBankAccount> saveMyBankAccount({
    required String bankCode,
    required String accountNumber,
    required String accountName,
  }) =>
      throw UnimplementedError();

  @override
  Future<List<InvoiceSummary>> getInvoices({
    int? year,
    int? month,
    String? status,
  }) async =>
      const [];

  @override
  Future<InvoiceDetail> generateSingleInvoice({
    required int contractId,
    required int year,
    required int month,
  }) =>
      throw UnimplementedError();

  @override
  Future<BatchGenerateResult> generateBatchInvoices({
    required int year,
    required int month,
  }) =>
      throw UnimplementedError();
}

void main() {
  test('MonthlyMeterItem.fromJson đọc đúng canEdit và editLockReason', () {
    final item = MonthlyMeterItem.fromJson({
      'contractId': 1,
      'roomId': 10,
      'roomCode': '101',
      'floor': 1,
      'tenantName': 'Khách thuê 1',
      'tenantPhone': '0910000001',
      'isRecorded': true,
      'oldElectricity': 10,
      'newElectricity': 100,
      'oldWater': 5,
      'newWater': 15,
      'roomRent': 1800000,
      'electricityPrice': 3500,
      'waterPrice': 15000,
      'serviceFee': 50000,
      'canEdit': false,
      'editLockReason': 'Đã ghi chỉ số cho kỳ sau, không thể sửa lại kỳ này.',
    });

    expect(item.canEdit, isFalse);
    expect(item.editLockReason, contains('kỳ sau'));
  });

  testWidgets('MeterReadingView hiển thị đúng editLockReason và khóa nút Lưu',
      (tester) async {
    final repo = _FakeBillingRepository()
      ..meterItems = const [
        MonthlyMeterItem(
          contractId: 1,
          roomId: 10,
          roomCode: '101',
          floor: 1,
          tenantName: 'Khách thuê 1',
          tenantPhone: '0910000001',
          isRecorded: true,
          oldElectricity: 10,
          newElectricity: 100,
          oldWater: 5,
          newWater: 15,
          roomRent: 1800000,
          electricityPrice: 3500,
          waterPrice: 15000,
          serviceFee: 50000,
          canEdit: false,
          editLockReason:
              'Đã ghi chỉ số cho kỳ sau, không thể sửa lại kỳ này để tránh lệch số liệu dây chuyền.',
        ),
      ];

    final vm = MeterReadingViewModel(repo, initialDate: DateTime(2026, 3));

    await tester.pumpWidget(
      ChangeNotifierProvider<MeterReadingViewModel>.value(
        value: vm,
        child: const MaterialApp(home: MeterReadingView()),
      ),
    );
    await tester.pumpAndSettle();

    expect(
      find.textContaining('Đã ghi chỉ số cho kỳ sau'),
      findsOneWidget,
    );

    final saveButton = tester.widget<FilledButton>(
      find.widgetWithText(FilledButton, 'Lưu chỉ số & qua phòng kế'),
    );
    expect(saveButton.onPressed, isNull);
  });

  test('MeterReadingViewModel lưu phòng 101 tự nhảy sang phòng 102 chưa ghi',
      () async {
    final repo = _FakeBillingRepository()
      ..meterItems = const [
        MonthlyMeterItem(
          contractId: 1,
          roomId: 10,
          roomCode: '101',
          floor: 1,
          tenantName: 'Khách 1',
          tenantPhone: '0910000001',
          isRecorded: false,
          oldElectricity: 0,
          oldWater: 0,
          roomRent: 1800000,
          electricityPrice: 3500,
          waterPrice: 15000,
          serviceFee: 50000,
          canEdit: true,
        ),
        MonthlyMeterItem(
          contractId: 2,
          roomId: 11,
          roomCode: '102',
          floor: 1,
          tenantName: 'Khách 2',
          tenantPhone: '0910000002',
          isRecorded: false,
          oldElectricity: 0,
          oldWater: 0,
          roomRent: 2200000,
          electricityPrice: 3500,
          waterPrice: 15000,
          serviceFee: 50000,
          canEdit: true,
        ),
      ];

    final vm = MeterReadingViewModel(repo, initialDate: DateTime(2026, 3));
    await vm.load();
    expect(vm.selectedItem?.roomCode, '101');

    final ok = await vm.saveCurrentReading(newElectricity: 120, newWater: 10);
    expect(ok, isTrue);
    expect(vm.selectedItem?.roomCode, '102');
    expect(vm.actionMessage, contains('tính lại hóa đơn chưa thu'));
  });

  test('InvoiceDetailViewModel chống bấm đúp markPaid khi hóa đơn đã PAID',
      () async {
    final repo = _FakeBillingRepository()
      ..detail = InvoiceDetail(
        id: 10,
        contractId: 1,
        meterReadingId: 99,
        code: 'INV-202603-001',
        hostelName: 'Khu trọ An',
        roomCode: '101',
        floor: 1,
        tenantName: 'Khách 1',
        tenantPhone: '0910000001',
        year: 2026,
        month: 3,
        oldElectricity: 0,
        newElectricity: 100,
        electricityUsage: 100,
        electricityPrice: 3500,
        electricityAmount: 350000,
        oldWater: 0,
        newWater: 10,
        waterUsage: 10,
        waterPrice: 15000,
        waterAmount: 150000,
        roomRent: 1800000,
        serviceFee: 50000,
        total: 2350000,
        status: 'UNPAID',
        createdAt: DateTime(2026, 3, 20),
        vietQr: const VietQrInfo(
          isConfigured: false,
          bankCode: '',
          bankName: '',
          bankBin: '',
          accountNumber: '',
          accountName: '',
          amount: 2350000,
          transferContent: 'INV-202603-001',
          qrPayload: '',
        ),
      );

    final vm = InvoiceDetailViewModel(repo, 10);
    await vm.load();

    expect(await vm.markPaid(), isTrue);
    expect(vm.invoice?.isPaid, isTrue);
    expect(await vm.markPaid(), isFalse);
    expect(repo.markPaidCallCount, 1);
  });
}