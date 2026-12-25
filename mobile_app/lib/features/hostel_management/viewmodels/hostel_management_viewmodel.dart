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

  String searchQuery = '';
  String? statusFilter;
  int? floorFilter;

  int get availableCount => rooms.where((r) => r.status == 'AVAILABLE').length;
  int get occupiedCount => rooms.where((r) => r.status == 'OCCUPIED').length;
  int get maintenanceCount => rooms.where((r) => r.status == 'MAINTENANCE').length;

  bool get hasActiveFilter =>
      searchQuery.trim().isNotEmpty || statusFilter != null || floorFilter != null;

  List<int> get availableFloors {
    final floors = rooms.map((r) => r.floor).toSet().toList()..sort();
    return floors;
  }

  List<RoomSummaryModel> get filteredRooms {
    final keyword = searchQuery.trim().toLowerCase();
    return rooms.where((r) {
      if (statusFilter != null && r.status != statusFilter) return false;
      if (floorFilter != null && r.floor != floorFilter) return false;
      if (keyword.isNotEmpty) {
        final inCode = r.code.toLowerCase().contains(keyword);
        final inAmenities = r.amenities.toLowerCase().contains(keyword);
        final inFloor = 'tầng ${r.floor}'.contains(keyword);
        if (!inCode && !inAmenities && !inFloor) return false;
      }
      return true;
    }).toList();
  }

  /// Nhóm toàn bộ phòng theo tầng (tăng dần)
  Map<int, List<RoomSummaryModel>> get roomsByFloor => _groupByFloor(rooms);

  /// Nhóm danh sách phòng sau khi áp dụng bộ lọc nhanh & tìm kiếm
  Map<int, List<RoomSummaryModel>> get filteredRoomsByFloor => _groupByFloor(filteredRooms);

  Map<int, List<RoomSummaryModel>> _groupByFloor(List<RoomSummaryModel> source) {
    final map = <int, List<RoomSummaryModel>>{};
    for (final r in source) {
      map.putIfAbsent(r.floor, () => []).add(r);
    }
    final sortedKeys = map.keys.toList()..sort();
    return {for (final k in sortedKeys) k: map[k]!};
  }

  void setSearchQuery(String value) {
    searchQuery = value;
    notifyListeners();
  }

  void setStatusFilter(String? status) {
    statusFilter = status;
    notifyListeners();
  }

  void setFloorFilter(int? floor) {
    floorFilter = floor;
    notifyListeners();
  }

  void clearFilters() {
    searchQuery = '';
    statusFilter = null;
    floorFilter = null;
    notifyListeners();
  }

  /// Xóa sạch cache trong bộ nhớ khi đăng xuất hoặc đổi tài khoản chủ trọ
  void clear() {
    hostel = null;
    rooms = [];
    errorMessage = null;
    searchQuery = '';
    statusFilter = null;
    floorFilter = null;
    isLoading = false;
    isSaving = false;
    notifyListeners();
  }

  Future<void> loadAll() async {
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      hostel = await _repo.fetchMyHostel();
      rooms = await _repo.fetchMyRooms();
      if (floorFilter != null && !availableFloors.contains(floorFilter)) {
        floorFilter = null;
      }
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
    if (room.status == 'OCCUPIED') {
      errorMessage = 'Phòng đang có người thuê (OCCUPIED), chỉ về Trống khi kết thúc hợp đồng.';
      notifyListeners();
      return false;
    }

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
