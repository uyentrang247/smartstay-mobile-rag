import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:image_picker/image_picker.dart';
import '../../discovery/models/discovery_models.dart';
import '../models/hostel_management_models.dart';
import '../repositories/hostel_management_repository.dart';

class HostelManagementViewModel extends ChangeNotifier {
  HostelManagementViewModel(this._repo);
  final HostelManagementRepository _repo;

  MyHostelModel? hostel;
  List<RoomSummaryModel> rooms = [];
  bool isLoading = false;
  bool isSaving = false;
  String? errorMessage;
  bool _disposed = false;

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }

  @override
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  int get availableCount => rooms.where((r) => r.status == 'AVAILABLE').length;
  int get occupiedCount => rooms.where((r) => r.status == 'OCCUPIED').length;
  int get maintenanceCount => rooms.where((r) => r.status == 'MAINTENANCE').length;

  /// Nhóm phòng theo tầng (tăng dần)
  Map<int, List<RoomSummaryModel>> get roomsByFloor {
    final map = <int, List<RoomSummaryModel>>{};
    for (final r in rooms) {
      map.putIfAbsent(r.floor, () => []).add(r);
    }
    final sortedKeys = map.keys.toList()..sort();
    return {for (final k in sortedKeys) k: map[k]!};
  }

  Future<void> loadAll() async {
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      hostel = await _repo.fetchMyHostel();
      rooms = await _repo.fetchMyRooms();
    } catch (e) {
      errorMessage = _extractMessage(e);
    } finally {
      isLoading = false;
      notifyListeners();
    }
  }

  Future<({double lat, double lng})?> fetchOneTapGps() async {
    errorMessage = null;
    try {
      return await _repo.getCurrentGpsOneTap();
    } catch (e) {
      errorMessage = _extractMessage(e);
      notifyListeners();
      return null;
    }
  }

  Future<bool> saveHostel(MyHostelModel updated) async {
    isSaving = true;
    errorMessage = null;
    notifyListeners();
    try {
      hostel = await _repo.updateMyHostel(updated);
      return true;
    } catch (e) {
      errorMessage = _extractMessage(e);
      return false;
    } finally {
      isSaving = false;
      notifyListeners();
    }
  }

  Future<bool> saveRoom({
    int? editingRoomId,
    required UpsertRoomPayload payload,
    List<XFile> newImages = const [],
  }) async {
    isSaving = true;
    errorMessage = null;
    notifyListeners();
    try {
      final roomId = editingRoomId ?? await _repo.createRoom(payload);
      if (editingRoomId != null) {
        await _repo.updateRoom(editingRoomId, payload);
      }
      if (newImages.isNotEmpty) {
        await _repo.uploadRoomImages(roomId, newImages);
      }
      rooms = await _repo.fetchMyRooms();
      return true;
    } catch (e) {
      errorMessage = _extractMessage(e);
      return false;
    } finally {
      isSaving = false;
      notifyListeners();
    }
  }

  Future<bool> toggleAvailableMaintenance(RoomSummaryModel room) async {
    final nextStatus = room.status == 'AVAILABLE' ? 'MAINTENANCE' : 'AVAILABLE';
    errorMessage = null;
    try {
      await _repo.updateRoomStatus(room.id, nextStatus);
      rooms = await _repo.fetchMyRooms();
      notifyListeners();
      return true;
    } catch (e) {
      errorMessage = _extractMessage(e);
      notifyListeners();
      return false;
    }
  }

  Future<bool> deleteRoom(int roomId) async {
    errorMessage = null;
    try {
      await _repo.deleteRoom(roomId);
      rooms = await _repo.fetchMyRooms();
      notifyListeners();
      return true;
    } catch (e) {
      errorMessage = _extractMessage(e);
      notifyListeners();
      return false;
    }
  }

  Future<bool> deleteImage(int roomId, int imageId) async {
    errorMessage = null;
    try {
      await _repo.deleteRoomImage(roomId, imageId);
      rooms = await _repo.fetchMyRooms();
      notifyListeners();
      return true;
    } catch (e) {
      errorMessage = _extractMessage(e);
      notifyListeners();
      return false;
    }
  }

  String _extractMessage(Object e) {
    if (e is DioException) {
      final data = e.response?.data;
      if (data is Map && data['message'] != null) return data['message'].toString();
      return e.message ?? 'Lỗi kết nối máy chủ.';
    }
    return e.toString().replaceFirst('Exception: ', '');
  }
}