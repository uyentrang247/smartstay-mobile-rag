import 'package:flutter/foundation.dart';

import '../models/billing_models.dart';
import '../repositories/billing_repository.dart';

class MeterReadingViewModel extends ChangeNotifier {
  MeterReadingViewModel(this._repository, {DateTime? initialDate}) {
    final now = initialDate ?? DateTime.now();
    year = now.year;
    month = now.month;
  }

  final BillingRepository _repository;

  late int year;
  late int month;
  List<MonthlyMeterItem> items = const [];
  int? selectedContractId;

  bool isLoading = false;
  bool isSaving = false;
  String? errorMessage;
  String? actionMessage;
  String? actionError;
  bool _disposed = false;

  MonthlyMeterItem? get selectedItem {
    if (items.isEmpty) return null;
    for (final item in items) {
      if (item.contractId == selectedContractId) return item;
    }
    return items.first;
  }

  int get recordedCount => items.where((e) => e.isRecorded).length;

  Future<void> load() async {
    isLoading = true;
    errorMessage = null;
    _notify();
    try {
      items = await _repository.getMonthlyMeters(year: year, month: month);
      _ensureValidSelection();
    } on BillingException catch (e) {
      errorMessage = e.message;
    } finally {
      isLoading = false;
      _notify();
    }
  }

  Future<void> previousMonth() async {
    if (month == 1) {
      month = 12;
      year -= 1;
    } else {
      month -= 1;
    }
    selectedContractId = null;
    await load();
  }

  Future<void> nextMonth() async {
    if (month == 12) {
      month = 1;
      year += 1;
    } else {
      month += 1;
    }
    selectedContractId = null;
    await load();
  }

  void selectContract(int contractId) {
    selectedContractId = contractId;
    actionError = null;
    actionMessage = null;
    _notify();
  }

  /// Lưu chỉ số phòng đang chọn, xong tự nhảy sang phòng kế tiếp chưa ghi chỉ số.
  Future<bool> saveCurrentReading({
    required int newElectricity,
    required int newWater,
  }) async {
    final current = selectedItem;
    if (current == null || isSaving) return false;

    isSaving = true;
    actionError = null;
    actionMessage = null;
    _notify();

    try {
      final saved = await _repository.upsertMeterReading(
        contractId: current.contractId,
        year: year,
        month: month,
        newElectricity: newElectricity,
        newWater: newWater,
      );

      items = await _repository.getMonthlyMeters(year: year, month: month);
      _advanceToNextRoom(current.contractId);

      actionMessage = saved.invoiceRecalculated
          ? 'Đã cập nhật phòng ${current.roomCode} và tính lại hóa đơn chưa thu (${formatVnd(saved.updatedInvoiceTotal ?? saved.estimatedTotal)}).'
          : 'Đã lưu chỉ số phòng ${current.roomCode}.';
      return true;
    } on BillingException catch (e) {
      actionError = e.message;
      return false;
    } finally {
      isSaving = false;
      _notify();
    }
  }

  Future<InvoiceDetail?> generateInvoiceForSelected() async {
    final current = selectedItem;
    if (current == null || isSaving) return null;

    isSaving = true;
    actionError = null;
    actionMessage = null;
    _notify();

    try {
      final created = await _repository.generateSingleInvoice(
        contractId: current.contractId,
        year: year,
        month: month,
      );
      items = await _repository.getMonthlyMeters(year: year, month: month);
      actionMessage = 'Đã xuất hóa đơn ${created.code} cho phòng ${current.roomCode}.';
      return created;
    } on BillingException catch (e) {
      actionError = e.message;
      return null;
    } finally {
      isSaving = false;
      _notify();
    }
  }

  void _ensureValidSelection() {
    if (items.isEmpty) {
      selectedContractId = null;
      return;
    }
    if (selectedContractId != null &&
        items.any((e) => e.contractId == selectedContractId)) {
      return;
    }
    final firstUnrecorded = items.where((e) => !e.isRecorded).firstOrNull;
    selectedContractId = (firstUnrecorded ?? items.first).contractId;
  }

  void _advanceToNextRoom(int savedContractId) {
    if (items.isEmpty) return;
    final currentIndex =
        items.indexWhere((e) => e.contractId == savedContractId);
    if (currentIndex == -1) {
      selectedContractId = items.first.contractId;
      return;
    }

    // Ưu tiên nhảy sang phòng chưa ghi kế tiếp
    for (var offset = 1; offset <= items.length; offset++) {
      final candidate = items[(currentIndex + offset) % items.length];
      if (!candidate.isRecorded) {
        selectedContractId = candidate.contractId;
        return;
      }
    }

    // Nếu tất cả đã ghi thì nhảy sang phòng tiếp theo trong danh sách
    selectedContractId = items[(currentIndex + 1) % items.length].contractId;
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}