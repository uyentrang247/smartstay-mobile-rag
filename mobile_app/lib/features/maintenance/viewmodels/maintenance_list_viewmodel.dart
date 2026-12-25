import 'package:flutter/foundation.dart';

import '../models/maintenance.dart';
import '../repositories/maintenance_repository.dart';

class MaintenanceListViewModel extends ChangeNotifier {
  MaintenanceListViewModel(this._repository);
  final MaintenanceRepository _repository;

  /// null = tất cả trạng thái.
  String? status;
  List<MaintenanceSummary> tickets = const [];
  bool isLoading = false;
  String? errorMessage;
  int _request = 0;
  bool _disposed = false;

  Future<void> changeStatus(String? value) {
    if (value == status) return Future.value();
    status = value;
    tickets = const [];
    return load();
  }

  Future<void> load() async {
    // Đổi bộ lọc nhanh thì chỉ nhận kết quả của lần tải mới nhất.
    final request = ++_request;
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await _repository.getTickets(status);
      if (request == _request) tickets = result;
    } on MaintenanceException catch (error) {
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
