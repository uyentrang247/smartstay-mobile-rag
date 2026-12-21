import 'package:flutter/foundation.dart';

import '../../../core/services/media_service.dart';
import '../models/contract.dart';
import '../repositories/contract_repository.dart';

class CreateContractViewModel extends ChangeNotifier {
  CreateContractViewModel(this._repository, this._media);
  final ContractRepository _repository;
  final MediaService _media;

  List<AvailableRoom> rooms = const [];
  AvailableRoom? selectedRoom;
  DateTime startDate = DateTime.now();
  PickedImage? front;
  PickedImage? back;
  bool isLoading = false;
  bool isSaving = false;

  /// Lỗi tải danh sách phòng.
  String? errorMessage;

  /// Lỗi khi bấm Tạo hợp đồng.
  String? submitError;
  bool _disposed = false;

  Future<void> loadRooms() async {
    isLoading = true;
    errorMessage = null;
    _notify();
    try {
      rooms = await _repository.getAvailableRooms();
    } on ContractException catch (error) {
      errorMessage = error.message;
    } finally {
      isLoading = false;
      _notify();
    }
  }

  void selectRoom(AvailableRoom? room) {
    selectedRoom = room;
    _notify();
  }

  void changeStartDate(DateTime date) {
    startDate = date;
    _notify();
  }

  Future<PickedImage?> pickImage({required bool fromCamera}) => _media.pickImage(fromCamera: fromCamera);

  void setImage(PickedImage image, {required bool isFront}) {
    if (isFront) {
      front = image;
    } else {
      back = image;
    }
    _notify();
  }

  Future<CreateContractResult?> submit({
    required String fullName,
    required String phone,
    required String email,
    required String citizenId,
    required int durationMonths,
    required int rent,
    required int deposit,
    required int initialElectricity,
    required int initialWater,
  }) async {
    if (isSaving) return null;
    final room = selectedRoom;
    final frontImage = front;
    final backImage = back;
    if (room == null || frontImage == null || backImage == null) {
      submitError = room == null ? 'Vui lòng chọn phòng.' : 'Cần chụp đủ CCCD mặt trước và mặt sau.';
      _notify();
      return null;
    }
    isSaving = true;
    submitError = null;
    _notify();
    try {
      return await _repository.create(
        roomId: room.id,
        fullName: fullName.trim(),
        phone: phone.trim(),
        email: email.trim(),
        citizenId: citizenId.trim(),
        startDate: startDate,
        durationMonths: durationMonths,
        rent: rent,
        deposit: deposit,
        initialElectricity: initialElectricity,
        initialWater: initialWater,
        front: frontImage,
        back: backImage,
      );
    } on ContractException catch (error) {
      submitError = error.message;
      return null;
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
