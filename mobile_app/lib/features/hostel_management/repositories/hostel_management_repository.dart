import 'package:dio/dio.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../../discovery/models/discovery_models.dart';
import '../models/hostel_management_models.dart';

class HostelManagementRepository {
  HostelManagementRepository(this._apiClient);
  final ApiClient _apiClient;

  Future<MyHostelModel> fetchMyHostel() async {
    final res = await _apiClient.dio.get('${ApiEndpoints.hostels}/my');
    return MyHostelModel.fromJson(res.data['data'] as Map<String, dynamic>);
  }

  Future<MyHostelModel> updateMyHostel(MyHostelModel hostel) async {
    final res = await _apiClient.dio.put(
      '${ApiEndpoints.hostels}/my',
      data: hostel.toUpdateJson(),
    );
    return MyHostelModel.fromJson(res.data['data'] as Map<String, dynamic>);
  }

  Future<({double lat, double lng})> getCurrentGpsOneTap() async {
    final enabled = await Geolocator.isLocationServiceEnabled();
    if (!enabled) throw Exception('Vui lòng bật GPS trên điện thoại.');

    var perm = await Geolocator.checkPermission();
    if (perm == LocationPermission.denied) {
      perm = await Geolocator.requestPermission();
    }
    if (perm == LocationPermission.denied || perm == LocationPermission.deniedForever) {
      throw Exception('Bạn chưa cấp quyền vị trí cho ứng dụng.');
    }

    final pos = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.high),
    );
    return (lat: pos.latitude, lng: pos.longitude);
  }

  Future<List<RoomSummaryModel>> fetchMyRooms() async {
    final res = await _apiClient.dio.get('${ApiEndpoints.rooms}/my');
    final list = (res.data['data'] as List<dynamic>? ?? []);
    return list.map((e) => RoomSummaryModel.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<int> createRoom(UpsertRoomPayload payload) async {
    final res = await _apiClient.dio.post(ApiEndpoints.rooms, data: payload.toJson());
    return (res.data['data'] as Map<String, dynamic>)['id'] as int;
  }

  Future<void> updateRoom(int roomId, UpsertRoomPayload payload) async {
    await _apiClient.dio.put('${ApiEndpoints.rooms}/$roomId', data: payload.toJson());
  }

  Future<void> updateRoomStatus(int roomId, String status) async {
    await _apiClient.dio.patch(
      '${ApiEndpoints.rooms}/$roomId/status',
      data: {'status': status},
    );
  }

  Future<void> deleteRoom(int roomId) async {
    await _apiClient.dio.delete('${ApiEndpoints.rooms}/$roomId');
  }

  Future<void> uploadRoomImages(int roomId, List<XFile> files) async {
    if (files.isEmpty) return;
    final multipartFiles = await Future.wait(
      files.map((f) => MultipartFile.fromFile(f.path, filename: f.name)),
    );
    final formData = FormData.fromMap({'files': multipartFiles});
    await _apiClient.dio.post('${ApiEndpoints.rooms}/$roomId/images', data: formData);
  }

  Future<void> deleteRoomImage(int roomId, int imageId) async {
    await _apiClient.dio.delete('${ApiEndpoints.rooms}/$roomId/images/$imageId');
  }
}