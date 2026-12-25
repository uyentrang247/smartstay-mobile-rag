import 'dart:typed_data';

import 'package:dio/dio.dart';

import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../../../core/network/api_error.dart';
import '../../../core/services/media_service.dart';
import '../models/maintenance.dart';

class MaintenanceException implements Exception {
  const MaintenanceException(this.message);
  final String message;
  @override
  String toString() => message;
}

class MaintenanceRepository {
  MaintenanceRepository(this._api);
  final ApiClient _api;

  static const _root = ApiEndpoints.maintenanceTickets;

  /// [status] null nghĩa là lấy mọi trạng thái.
  Future<List<MaintenanceSummary>> getTickets(String? status) => _guard(() async {
    final response = await _api.dio.get<Map<String, dynamic>>(_root, queryParameters: {'status': ?status});
    return (response.data!['data'] as List)
        .cast<Map<String, dynamic>>()
        .map(MaintenanceSummary.fromJson)
        .toList();
  });

  Future<MaintenanceDetail> getDetail(int id) => _guard(() async {
    final response = await _api.dio.get<Map<String, dynamic>>('$_root/$id');
    return MaintenanceDetail.fromJson(response.data!['data'] as Map<String, dynamic>);
  });

  /// Ảnh báo hỏng không có link công khai nên phải tải bằng Dio (có kèm JWT).
  Future<Uint8List> getImage(int id, int imageId) => _guard(() async {
    final response = await _api.dio.get<List<int>>(
      '$_root/$id/images/$imageId',
      options: Options(responseType: ResponseType.bytes),
    );
    return Uint8List.fromList(response.data ?? const []);
  });

  Future<void> create({
    required String category,
    required String description,
    required List<PickedImage> images,
  }) => _guard(() async {
    final form = FormData.fromMap({'category': category, 'description': description});
    for (final image in images) {
      form.files.add(MapEntry('images', MultipartFile.fromBytes(image.bytes, filename: image.name)));
    }
    await _api.dio.post<void>(_root, data: form);
  });

  Future<void> cancel(int id) => _guard(() => _api.dio.post<void>('$_root/$id/cancel'));

  Future<void> accept(int id) => _guard(() => _api.dio.post<void>('$_root/$id/accept'));

  Future<void> complete(int id, String note) =>
      _guard(() => _api.dio.post<void>('$_root/$id/complete', data: {'note': note}));

  static Future<T> _guard<T>(Future<T> Function() action) async {
    try {
      return await action();
    } on DioException catch (error) {
      throw MaintenanceException(apiErrorMessage(error));
    }
  }
}
