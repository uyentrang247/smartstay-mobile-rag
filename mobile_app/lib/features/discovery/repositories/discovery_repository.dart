import 'package:dio/dio.dart';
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
  DiscoveryRepository(this._apiClient, {Dio? geocodingDio})
      : _geocodingDio = geocodingDio ??
            Dio(
              BaseOptions(
                baseUrl: 'https://nominatim.openstreetmap.org',
                connectTimeout: const Duration(seconds: 8),
                receiveTimeout: const Duration(seconds: 10),
                headers: const {
                  'User-Agent': 'SmartStayRentalApp/1.0 (com.smartstay.rental_management_app)',
                  'Accept-Language': 'vi,en;q=0.8',
                },
              ),
            );

  final ApiClient _apiClient;
  final Dio _geocodingDio;

  // Tọa độ mặc định TP. Quy Nhơn (khu vực ĐH Quy Nhơn)
  static const LatLng defaultQuyNhon = LatLng(13.7590, 109.2190);

  static String formatCoordinates(LatLng point) =>
      '${point.latitude.toStringAsFixed(5)}, ${point.longitude.toStringAsFixed(5)}';

  static String formatNominatimAddress(Map<String, dynamic> data, LatLng fallbackPoint) {
    final address = data['address'];
    final name = (data['name'] as String?)?.trim() ?? '';
    final displayName = (data['display_name'] as String?)?.trim() ?? '';

    if (address is Map<String, dynamic>) {
      final houseNumber = (address['house_number'] as String?)?.trim() ?? '';
      final road = (address['road'] as String? ??
              address['pedestrian'] as String? ??
              address['footway'] as String? ??
              address['residential'] as String? ??
              '')
          .trim();
      final streetLine = [houseNumber, road].where((s) => s.isNotEmpty).join(' ');

      final ward = (address['quarter'] as String? ??
              address['neighbourhood'] as String? ??
              address['suburb'] as String? ??
              address['village'] as String? ??
              address['hamlet'] as String? ??
              '')
          .trim();
      final district = (address['city_district'] as String? ??
              address['county'] as String? ??
              address['town'] as String? ??
              '')
          .trim();
      final city = (address['city'] as String? ??
              address['province'] as String? ??
              address['state'] as String? ??
              '')
          .trim();

      final parts = <String>[];
      void addUnique(String value) {
        if (value.isEmpty) return;
        final lower = value.toLowerCase();
        if (parts.any((p) => p.toLowerCase() == lower)) return;
        parts.add(value);
      }

      if (name.isNotEmpty && name.toLowerCase() != road.toLowerCase()) {
        addUnique(name);
      }
      addUnique(streetLine);
      addUnique(ward);
      addUnique(district);
      addUnique(city);

      if (parts.length >= 2) {
        return parts.join(', ');
      }
    }

    if (displayName.isNotEmpty) {
      return displayName;
    }
    return formatCoordinates(fallbackPoint);
  }

  /// Lấy địa chỉ chi tiết từ tọa độ (Reverse Geocoding qua OpenStreetMap Nominatim).
  Future<String> reverseGeocode(LatLng point) async {
    try {
      final res = await _geocodingDio.get(
        '/reverse',
        queryParameters: {
          'format': 'jsonv2',
          'lat': point.latitude,
          'lon': point.longitude,
          'zoom': 18,
          'addressdetails': 1,
          'accept-language': 'vi',
        },
      );
      if (res.data is Map<String, dynamic>) {
        return formatNominatimAddress(res.data as Map<String, dynamic>, point);
      }
      return formatCoordinates(point);
    } catch (_) {
      return formatCoordinates(point);
    }
  }

  /// Tìm tọa độ từ chuỗi địa chỉ người dùng gõ vào thanh tìm kiếm.
  Future<List<GeocodedPlace>> searchPlaces(String query) async {
    final trimmed = query.trim();
    if (trimmed.isEmpty) return [];

    try {
      final res = await _geocodingDio.get(
        '/search',
        queryParameters: {
          'format': 'jsonv2',
          'q': trimmed,
          'limit': 5,
          'addressdetails': 1,
          'countrycodes': 'vn',
          'accept-language': 'vi',
        },
      );
      final list = res.data is List<dynamic> ? res.data as List<dynamic> : const [];
      final results = <GeocodedPlace>[];
      for (final item in list) {
        if (item is! Map<String, dynamic>) continue;
        final lat = double.tryParse(item['lat']?.toString() ?? '');
        final lon = double.tryParse(item['lon']?.toString() ?? '');
        if (lat == null || lon == null) continue;
        final point = LatLng(lat, lon);
        final formatted = formatNominatimAddress(item, point);
        results.add(
          GeocodedPlace(
            displayName: formatted,
            latitude: lat,
            longitude: lon,
          ),
        );
      }
      return results;
    } catch (_) {
      return [];
    }
  }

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
        'hostelId': ?hostelId,
        'minRent': ?minRent,
        'maxRent': ?maxRent,
        'floor': ?floor,
        'minCapacity': ?minCapacity,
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