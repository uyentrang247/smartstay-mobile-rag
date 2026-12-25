import 'package:flutter/foundation.dart';

import '../models/billing_models.dart';
import '../repositories/billing_repository.dart';

class InvoiceListViewModel extends ChangeNotifier {
  InvoiceListViewModel(
    this._repository, {
    required this.isLandlord,
    DateTime? initialDate,
  }) {
    final now = initialDate ?? DateTime.now();
    year = now.year;
    month = now.month;
  }

  final BillingRepository _repository;
  final bool isLandlord;

  late int year;
  late int month;
  bool filterByMonth = false;
  String? statusFilter; // null = tất cả, 'UNPAID', 'PAID'

  List<InvoiceSummary> invoices = const [];
  List<BankOption> supportedBanks = const [];
  LandlordBankAccount? bankAccount;

  bool isLoading = false;
  bool isSubmitting = false;
  String? errorMessage;
  String? actionMessage;
  String? actionError;
  bool _disposed = false;

  Future<void> load() async {
    isLoading = true;
    errorMessage = null;
    _notify();
    try {
      invoices = await _repository.getInvoices(
        year: filterByMonth ? year : null,
        month: filterByMonth ? month : null,
        status: statusFilter,
      );
      if (isLandlord) {
        if (supportedBanks.isEmpty) {
          supportedBanks = await _repository.getSupportedBanks();
        }
        bankAccount = await _repository.getMyBankAccount();
      }
    } on BillingException catch (e) {
      errorMessage = e.message;
    } finally {
      isLoading = false;
      _notify();
    }
  }

  Future<void> setStatusFilter(String? status) async {
    if (statusFilter == status) return;
    statusFilter = status;
    await load();
  }

  Future<void> toggleFilterByMonth(bool value) async {
    filterByMonth = value;
    await load();
  }

  Future<void> previousMonth() async {
    if (month == 1) {
      month = 12;
      year -= 1;
    } else {
      month -= 1;
    }
    filterByMonth = true;
    await load();
  }

  Future<void> nextMonth() async {
    if (month == 12) {
      month = 1;
      year += 1;
    } else {
      month += 1;
    }
    filterByMonth = true;
    await load();
  }

  Future<BatchGenerateResult?> generateBatchForCurrentMonth() async {
    if (isSubmitting) return null;
    isSubmitting = true;
    actionError = null;
    actionMessage = null;
    _notify();
    try {
      final result = await _repository.generateBatchInvoices(
        year: year,
        month: month,
      );
      actionMessage =
          'Đã xuất ${result.createdCount} hóa đơn '
          '(bỏ qua ${result.skippedAlreadyInvoiced} đã có, ${result.skippedMissingMeter} chưa ghi điện nước).';
      invoices = await _repository.getInvoices(
        year: filterByMonth ? year : null,
        month: filterByMonth ? month : null,
        status: statusFilter,
      );
      return result;
    } on BillingException catch (e) {
      actionError = e.message;
      return null;
    } finally {
      isSubmitting = false;
      _notify();
    }
  }

  Future<bool> saveBankAccount({
    required String bankCode,
    required String accountNumber,
    required String accountName,
  }) async {
    if (isSubmitting) return false;
    isSubmitting = true;
    actionError = null;
    actionMessage = null;
    _notify();
    try {
      bankAccount = await _repository.saveMyBankAccount(
        bankCode: bankCode,
        accountNumber: accountNumber,
        accountName: accountName,
      );
      actionMessage = 'Đã lưu tài khoản nhận tiền ${bankAccount!.bankName}.';
      return true;
    } on BillingException catch (e) {
      actionError = e.message;
      return false;
    } finally {
      isSubmitting = false;
      _notify();
    }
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