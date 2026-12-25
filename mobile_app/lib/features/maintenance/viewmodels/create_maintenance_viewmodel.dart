import 'package:flutter/foundation.dart';

import '../../../core/services/media_service.dart';
import '../models/maintenance.dart';
import '../repositories/maintenance_repository.dart';

class CreateMaintenanceViewModel extends ChangeNotifier {
  CreateMaintenanceViewModel(this._repository, this._media);
  final MaintenanceRepository _repository;
  final MediaService _media;

  final List<PickedImage> images = [];
  bool isSaving = false;
  String? submitError;
  bool _disposed = false;

  bool get canAddImage => images.length < maxMaintenanceImages;

  Future<PickedImage?> pickImage({required bool fromCamera}) => _media.pickImage(fromCamera: fromCamera);

  void addImage(PickedImage image) {
    if (!canAddImage) return;
    images.add(image);
    _notify();
  }

  void removeImage(int index) {
    images.removeAt(index);
    _notify();
  }

  Future<bool> submit({required String category, required String description}) async {
    // Chặn bấm đúp để không gửi 2 phiếu giống nhau.
    if (isSaving) return false;
    isSaving = true;
    submitError = null;
    _notify();
    try {
      await _repository.create(category: category, description: description.trim(), images: List.of(images));
      return true;
    } on MaintenanceException catch (error) {
      submitError = error.message;
      return false;
    } finally {
      isSaving = false;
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
