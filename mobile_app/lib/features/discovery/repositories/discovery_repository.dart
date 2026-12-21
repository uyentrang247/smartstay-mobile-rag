import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../models/discovery_models.dart';

class GpsLocationResult {
  final LatLng point;
  final bool usedFallback;
  final String? notice;

  GpsLocationResult({required this.point, required this.usedFallback, this.notice});
}

class DiscoveryRepository {
  DiscoveryRepository(this._apiClient);
  final ApiClient _apiClient;

  // Tọa độ mặc định TP. Quy Nhơn (khu vực ĐH Quy Nhơn)
  static const LatLng defaultQuyNhon = LatLng(13.7590, 109.2190);

  Future<GpsLocationResult> getCurrentLocationSafe() async {
    try {
      final serviceEnabled = await Geolocator.isLocationServiceEnabled();
      if (!serviceEnabled) {
        return GpsLocationResult(
          point: defaultQuyNhon,
          usedFallback: true,
          notice: 'GPS đang tắt. Đang hiển thị tâm mặc định TP. Quy Nhơn.',
        );
      }

      var permission = await Geolocator.checkPermission();
      if (permission == LocationPermission.denied) {
        permission = await Geolocator.requestPermission();
      }

      if (permission == LocationPermission.denied ||
          permission == LocationPermission.deniedForever) {
        return GpsLocationResult(
          point: defaultQuyNhon,
          usedFallback: true,
          notice: 'Chưa cấp quyền GPS. Đang dùng tâm mặc định TP. Quy Nhơn.',
        );
      }

      final pos = await Geolocator.getCurrentPosition(
        locationSettings: const LocationSettings(
          accuracy: LocationAccuracy.medium,
          timeLimit: Duration(seconds: 8),
        ),
      );
      return GpsLocationResult(
        point: LatLng(pos.latitude, pos.longitude),
        usedFallback: false,
      );
    } catch (_) {
      return GpsLocationResult(
        point: defaultQuyNhon,
        usedFallback: true,
        notice: 'Không lấy được GPS. Đang dùng tâm mặc định TP. Quy Nhơn.',
      );
    }
  }

  Future<List<LandmarkModel>> fetchLandmarks() async {
    final res = await _apiClient.dio.get(ApiEndpoints.landmarks);
    final list = (res.data['data'] as List<dynamic>? ?? []);
    return list.map((e) => LandmarkModel.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<List<NearbyHostelModel>> fetchNearbyHostels({
    required double lat,
    required double lng,
    required double radiusKm,
  }) async {
    final res = await _apiClient.dio.get(
      ApiEndpoints.nearbyHostels,
      queryParameters: {'lat': lat, 'lng': lng, 'radiusKm': radiusKm},
    );
    final list = (res.data['data'] as List<dynamic>? ?? []);
    return list.map((e) => NearbyHostelModel.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<List<RoomSummaryModel>> fetchAvailableRooms({
    int? hostelId,
    double? minRent,
    double? maxRent,
    int? floor,
    int? minCapacity,
  }) async {
    final res = await _apiClient.dio.get(
      ApiEndpoints.rooms,
      queryParameters: {
        'status': 'AVAILABLE',
        if (hostelId != null) 'hostelId': hostelId,
        if (minRent != null) 'minRent': minRent,
        if (maxRent != null) 'maxRent': maxRent,
        if (floor != null) 'floor': floor,
        if (minCapacity != null) 'minCapacity': minCapacity,
      },
    );
    final list = (res.data['data'] as List<dynamic>? ?? []);
    return list.map((e) => RoomSummaryModel.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<RoomDetailModel> fetchRoomDetail(int roomId) async {
    final res = await _apiClient.dio.get('${ApiEndpoints.rooms}/$roomId');
    return RoomDetailModel.fromJson(res.data['data'] as Map<String, dynamic>);
  }
}