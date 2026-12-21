import 'package:flutter/foundation.dart';
import 'package:latlong2/latlong.dart';
import '../models/discovery_models.dart';
import '../repositories/discovery_repository.dart';

class DiscoveryViewModel extends ChangeNotifier {
  DiscoveryViewModel(this._repo);
  final DiscoveryRepository _repo;

  LatLng center = DiscoveryRepository.defaultQuyNhon;
  double radiusKm = 3;
  LandmarkModel? selectedLandmark;
  int? selectedHostelId;

  List<LandmarkModel> landmarks = [];
  List<NearbyHostelModel> hostels = [];
  List<RoomSummaryModel> rooms = [];
  RoomDetailModel? roomDetail;

  bool isLoadingMap = false;
  bool isLoadingRooms = false;
  bool isLoadingDetail = false;
  String? errorMessage;
  String? gpsNotice;

  Future<void> initDiscovery() async {
    isLoadingMap = true;
    errorMessage = null;
    notifyListeners();

    try {
      final gps = await _repo.getCurrentLocationSafe();
      center = gps.point;
      gpsNotice = gps.notice;
      landmarks = await _repo.fetchLandmarks();
      await _loadNearbyInternal();
    } catch (e) {
      errorMessage = 'Không tải được dữ liệu bản đồ: $e';
    } finally {
      isLoadingMap = false;
      notifyListeners();
    }
  }

  Future<void> useCurrentGps() async {
    selectedLandmark = null;
    isLoadingMap = true;
    notifyListeners();
    try {
      final gps = await _repo.getCurrentLocationSafe();
      center = gps.point;
      gpsNotice = gps.notice;
      await _loadNearbyInternal();
    } catch (e) {
      errorMessage = 'Lỗi tải nhà trọ gần bạn: $e';
    } finally {
      isLoadingMap = false;
      notifyListeners();
    }
  }

  Future<void> selectLandmark(LandmarkModel landmark) async {
    selectedLandmark = landmark;
    gpsNotice = 'Đang tìm quanh mốc: ${landmark.name}';
    center = LatLng(landmark.latitude, landmark.longitude);
    await reloadNearby();
  }

  Future<void> changeRadius(double km) async {
    radiusKm = km;
    await reloadNearby();
  }

  void focusHostel(int hostelId) {
    selectedHostelId = hostelId;
    notifyListeners();
  }

  Future<void> reloadNearby() async {
    isLoadingMap = true;
    errorMessage = null;
    notifyListeners();
    try {
      await _loadNearbyInternal();
    } catch (e) {
      errorMessage = 'Lỗi lọc nhà trọ: $e';
    } finally {
      isLoadingMap = false;
      notifyListeners();
    }
  }

  Future<void> _loadNearbyInternal() async {
    hostels = await _repo.fetchNearbyHostels(
      lat: center.latitude,
      lng: center.longitude,
      radiusKm: radiusKm,
    );
    selectedHostelId = hostels.isNotEmpty ? hostels.first.id : null;
  }

  Future<void> loadRooms({
    int? hostelId,
    double? minRent,
    double? maxRent,
    int? floor,
    int? minCapacity,
  }) async {
    isLoadingRooms = true;
    errorMessage = null;
    notifyListeners();
    try {
      rooms = await _repo.fetchAvailableRooms(
        hostelId: hostelId,
        minRent: minRent,
        maxRent: maxRent,
        floor: floor,
        minCapacity: minCapacity,
      );
    } catch (e) {
      errorMessage = 'Không tải được danh sách phòng: $e';
    } finally {
      isLoadingRooms = false;
      notifyListeners();
    }
  }

  Future<void> loadRoomDetail(int roomId) async {
    isLoadingDetail = true;
    errorMessage = null;
    notifyListeners();
    try {
      roomDetail = await _repo.fetchRoomDetail(roomId);
    } catch (e) {
      errorMessage = 'Không tải được chi tiết phòng: $e';
    } finally {
      isLoadingDetail = false;
      notifyListeners();
    }
  }
}