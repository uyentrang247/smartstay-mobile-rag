import 'package:flutter/foundation.dart';

import '../models/billing_models.dart';
import '../repositories/billing_repository.dart';

class InvoiceDetailViewModel extends ChangeNotifier {
  InvoiceDetailViewModel(this._repository, this.invoiceId);

  final BillingRepository _repository;
  final int invoiceId;

  InvoiceDetail? invoice;
  bool isLoading = false;
  bool isPaying = false;
  String? errorMessage;
  String? actionError;
  bool _disposed = false;

  Future<void> load() async {
    isLoading = true;
    errorMessage = null;
    _notify();
    try {
      invoice = await _repository.getInvoiceDetail(invoiceId);
    } on BillingException catch (e) {
      errorMessage = e.message;
    } finally {
      isLoading = false;
      _notify();
    }
  }

  /// Chống bấm đúp ở UI bằng cờ isPaying và ở Backend bằng ExecuteUpdateAsync.
  Future<bool> markPaid() async {
    if (isPaying || invoice == null || invoice!.isPaid) return false;
    isPaying = true;
    actionError = null;
    _notify();
    try {
      invoice = await _repository.markInvoicePaid(invoiceId);
      return true;
    } on BillingException catch (e) {
      actionError = e.message;
      return false;
    } finally {
      isPaying = false;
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