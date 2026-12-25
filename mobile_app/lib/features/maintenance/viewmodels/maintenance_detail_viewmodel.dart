import 'package:flutter/foundation.dart';

import '../models/maintenance.dart';
import '../repositories/maintenance_repository.dart';

class MaintenanceDetailViewModel extends ChangeNotifier {
  MaintenanceDetailViewModel(this._repository, this.ticketId);
  final MaintenanceRepository _repository;
  final int ticketId;

  MaintenanceDetail? ticket;
  bool isSaving = false;
  String? errorMessage;
  String? actionError;
  final _images = <int, Future<Uint8List>>{};
  bool _disposed = false;

  /// Giữ lại Future để màn hình vẽ lại không tải lại ảnh.
  Future<Uint8List> image(int imageId) => _images[imageId] ??= _repository.getImage(ticketId, imageId);

  Future<void> load() async {
    errorMessage = null;
    _notify();
    try {
      ticket = await _repository.getDetail(ticketId);
    } on MaintenanceException catch (error) {
      errorMessage = error.message;
    }
    _notify();
  }

  Future<bool> cancel() => _act(() => _repository.cancel(ticketId));
  Future<bool> accept() => _act(() => _repository.accept(ticketId));
  Future<bool> complete(String note) => _act(() => _repository.complete(ticketId, note.trim()));

  Future<bool> _act(Future<void> Function() action) async {
    if (isSaving) return false;
    isSaving = true;
    actionError = null;
    _notify();
    try {
      await action();
    } on MaintenanceException catch (error) {
      actionError = error.message;
    }
    // Kể cả khi lỗi cũng tải lại, vì bên kia có thể vừa đổi trạng thái phiếu.
    await load();
    isSaving = false;
    _notify();
    return actionError == null;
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
