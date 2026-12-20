import 'package:flutter/foundation.dart';

import '../models/contract.dart';
import '../repositories/contract_repository.dart';

class ContractListViewModel extends ChangeNotifier {
  ContractListViewModel(this._repository);
  final ContractRepository _repository;

  String status = 'ACTIVE';
  List<ContractSummary> contracts = const [];
  bool isLoading = false;
  String? errorMessage;
  int _request = 0;
  bool _disposed = false;

  Future<void> changeStatus(String value) {
    if (value == status) return Future.value();
    status = value;
    contracts = const [];
    return load();
  }

  Future<void> load() async {
    // Chuyển tab nhanh thì chỉ nhận kết quả của lần tải mới nhất.
    final request = ++_request;
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await _repository.getContracts(status);
      if (request == _request) contracts = result;
    } on ContractException catch (error) {
      if (request == _request) errorMessage = error.message;
    } finally {
      if (request == _request && !_disposed) {
        isLoading = false;
        notifyListeners();
      }
    }
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
