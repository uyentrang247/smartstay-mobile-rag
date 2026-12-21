import 'package:flutter/foundation.dart';

import '../../../core/services/media_service.dart';
import '../models/contract.dart';
import '../repositories/contract_repository.dart';

class ContractDetailViewModel extends ChangeNotifier {
  ContractDetailViewModel(this._repository, this._media, this.contractId);
  final ContractRepository _repository;
  final MediaService _media;
  final int contractId;

  ContractDetail? contract;
  bool isLoading = false;
  bool isSaving = false;
  String? errorMessage;

  /// Lỗi của thao tác vừa bấm (gia hạn, thêm người...), khác với lỗi tải trang.
  String? actionError;
  bool _disposed = false;

  Future<void> load() async {
    isLoading = true;
    errorMessage = null;
    _notify();
    try {
      contract = await _repository.getDetail(contractId);
    } on ContractException catch (error) {
      errorMessage = error.message;
    } finally {
      isLoading = false;
      _notify();
    }
  }

  Future<bool> extend(int months) => _save(() => _repository.extend(contractId, months));

  /// Trả về cảnh báo nợ để View hỏi lại chủ trọ; null khi đã kết thúc hoặc có lỗi.
  Future<UnpaidWarning?> end({bool confirmUnpaid = false}) async {
    UnpaidWarning? warning;
    await _save(() async => warning = await _repository.end(contractId, confirmUnpaid: confirmUnpaid));
    return warning;
  }

  Future<bool> addMember({
    required String fullName,
    required String citizenId,
    required String phone,
    PickedImage? front,
    PickedImage? back,
  }) => _save(
    () => _repository.addMember(
      contractId,
      fullName: fullName.trim(),
      citizenId: citizenId.trim(),
      phone: phone.trim(),
      front: front,
      back: back,
    ),
  );

  Future<bool> removeMember(int memberId) => _save(() => _repository.removeMember(contractId, memberId));

  Future<Uint8List> loadCitizenImage({int? memberId, required bool front}) =>
      _repository.getCitizenImage(contractId, memberId: memberId, front: front);

  Future<PickedImage?> pickImage({required bool fromCamera}) => _media.pickImage(fromCamera: fromCamera);

  /// Khóa nút trong lúc gọi API để không gửi trùng, xong thì tải lại hợp đồng.
  Future<bool> _save(Future<void> Function() action) async {
    if (isSaving) return false;
    isSaving = true;
    actionError = null;
    _notify();
    try {
      await action();
    } on ContractException catch (error) {
      actionError = error.message;
      return false;
    } finally {
      isSaving = false;
      _notify();
    }
    await load();
    return true;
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
