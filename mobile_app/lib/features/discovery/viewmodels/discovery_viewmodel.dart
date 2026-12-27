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
  bool isCustomLocation = false;
  int? selectedHostelId;

  String selectedAddress = '';
  bool isResolvingAddress = false;
  bool isSearchingAddress = false;
  List<GeocodedPlace> searchSuggestions = [];

  List<LandmarkModel> landmarks = [];
  List<NearbyHostelModel> hostels = [];
  List<RoomSummaryModel> rooms = [];
  RoomDetailModel? roomDetail;

  bool isLoadingMap = false;
  bool isLoadingRooms = false;
  bool isLoadingDetail = false;
  String? errorMessage;
  String? gpsNotice;

  int _selectionRequestId = 0;

  bool get isUsingGps => selectedLandmark == null && !isCustomLocation;

  Future<void> initDiscovery() async {
    final requestId = ++_selectionRequestId;
    isLoadingMap = true;
    errorMessage = null;
    notifyListeners();

    try {
      final gps = await _repo.getCurrentLocationSafe();
      if (requestId != _selectionRequestId) return;
      center = gps.point;
      gpsNotice = gps.notice;
      selectedLandmark = null;
      isCustomLocation = false;

      landmarks = await _repo.fetchLandmarks();
      if (requestId != _selectionRequestId) return;

      await Future.wait([
        _loadNearbyInternal(),
        _resolveAddressFor(center, requestId),
      ]);
    } catch (e) {
      if (requestId == _selectionRequestId) {
        errorMessage = 'Không tải được dữ liệu bản đồ: $e';
      }
    } finally {
      if (requestId == _selectionRequestId) {
        isLoadingMap = false;
        notifyListeners();
      }
    }
  }

  Future<void> useCurrentGps() async {
    final requestId = ++_selectionRequestId;
    selectedLandmark = null;
    isCustomLocation = false;
    searchSuggestions = [];
    isLoadingMap = true;
    errorMessage = null;
    notifyListeners();
    try {
      final gps = await _repo.getCurrentLocationSafe();
      if (requestId != _selectionRequestId) return;
      center = gps.point;
      gpsNotice = gps.notice;
      await Future.wait([
        _loadNearbyInternal(),
        _resolveAddressFor(center, requestId),
      ]);
    } catch (e) {
      if (requestId == _selectionRequestId) {
        errorMessage = 'Lỗi tải nhà trọ gần bạn: $e';
      }
    } finally {
      if (requestId == _selectionRequestId) {
        isLoadingMap = false;
        notifyListeners();
      }
    }
  }

  Future<void> selectLandmark(LandmarkModel landmark) async {
    ++_selectionRequestId;
    selectedLandmark = landmark;
    isCustomLocation = false;
    isResolvingAddress = false;
    searchSuggestions = [];
    selectedAddress = landmark.name;
    gpsNotice = 'Đang tìm quanh mốc: ${landmark.name}';
    center = LatLng(landmark.latitude, landmark.longitude);
    await reloadNearby();
  }

  /// Chọn trực tiếp một điểm trên bản đồ: cập nhật tâm tìm kiếm,
  /// tự động lấy địa chỉ hiển thị lên thanh tìm kiếm và tìm nhà trọ gần điểm đó.
  Future<void> selectPointOnMap(LatLng point) async {
    final requestId = ++_selectionRequestId;
    center = point;
    selectedLandmark = null;
    isCustomLocation = true;
    searchSuggestions = [];
    isResolvingAddress = true;
    isLoadingMap = true;
    errorMessage = null;
    gpsNotice = 'Đang xác định địa chỉ tại điểm đã chọn...';
    notifyListeners();

    final addressFuture = _resolveAddressFor(point, requestId);
    final nearbyFuture = _loadNearbyInternal().catchError((e) {
      if (requestId == _selectionRequestId) {
        errorMessage = 'Lỗi lọc nhà trọ: $e';
      }
    });

    await Future.wait([addressFuture, nearbyFuture]);

    if (requestId == _selectionRequestId) {
      isLoadingMap = false;
      gpsNotice = null;
      notifyListeners();
    }
  }

  Future<void> _resolveAddressFor(LatLng point, int requestId) async {
    isResolvingAddress = true;
    notifyListeners();
    final address = await _repo.reverseGeocode(point);
    if (requestId != _selectionRequestId) return;
    selectedAddress = address;
    isResolvingAddress = false;
    notifyListeners();
  }

  /// Tìm địa điểm theo từ khóa người dùng nhập vào thanh tìm kiếm.
  Future<bool> searchByAddress(String query) async {
    final trimmed = query.trim();
    if (trimmed.isEmpty) {
      searchSuggestions = [];
      notifyListeners();
      return false;
    }

    isSearchingAddress = true;
    errorMessage = null;
    notifyListeners();

    try {
      final results = await _repo.searchPlaces(trimmed);
      isSearchingAddress = false;
      if (results.isEmpty) {
        searchSuggestions = [];
        gpsNotice = 'Không tìm thấy địa chỉ "$trimmed". Bạn có thể chạm trực tiếp lên bản đồ.';
        notifyListeners();
        return false;
      }

      if (results.length == 1) {
        await selectSearchPlace(results.first);
        return true;
      }

      searchSuggestions = results;
      gpsNotice = null;
      notifyListeners();
      return true;
    } catch (e) {
      isSearchingAddress = false;
      gpsNotice = 'Không tìm được địa chỉ lúc này.';
      notifyListeners();
      return false;
    }
  }

  Future<void> selectSearchPlace(GeocodedPlace place) async {
    ++_selectionRequestId;
    center = LatLng(place.latitude, place.longitude);
    selectedLandmark = null;
    isCustomLocation = true;
    isResolvingAddress = false;
    selectedAddress = place.displayName;
    searchSuggestions = [];
    gpsNotice = null;
    await reloadNearby();
  }

  void clearSearchSuggestions() {
    if (searchSuggestions.isEmpty) return;
    searchSuggestions = [];
    notifyListeners();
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