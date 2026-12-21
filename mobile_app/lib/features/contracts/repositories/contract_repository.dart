import 'dart:typed_data';

import 'package:dio/dio.dart';

import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../../../core/services/media_service.dart';
import '../models/contract.dart';

class ContractException implements Exception {
  const ContractException(this.message);
  final String message;
  @override
  String toString() => message;
}

class ContractRepository {
  ContractRepository(this._api);
  final ApiClient _api;

  static const _root = ApiEndpoints.contracts;

  Future<List<ContractSummary>> getContracts(String status) => _guard(() async {
    final response = await _api.dio.get<Map<String, dynamic>>(_root, queryParameters: {'status': status});
    return _list(response).map(ContractSummary.fromJson).toList();
  });

  Future<ContractDetail> getDetail(int id) => _guard(() async {
    final response = await _api.dio.get<Map<String, dynamic>>('$_root/$id');
    return ContractDetail.fromJson(_map(response));
  });

  Future<List<AvailableRoom>> getAvailableRooms() => _guard(() async {
    final response = await _api.dio.get<Map<String, dynamic>>('$_root/available-rooms');
    return _list(response).map(AvailableRoom.fromJson).toList();
  });

  Future<CreateContractResult> create({
    required int roomId,
    required String fullName,
    required String phone,
    required String email,
    required String citizenId,
    required DateTime startDate,
    required int durationMonths,
    required int rent,
    required int deposit,
    required int initialElectricity,
    required int initialWater,
    required PickedImage front,
    required PickedImage back,
  }) => _guard(() async {
    final response = await _api.dio.post<Map<String, dynamic>>(
      _root,
      data: FormData.fromMap({
        'roomId': roomId,
        'fullName': fullName,
        'phone': phone,
        'email': email,
        'citizenId': citizenId,
        'startDate': startDate.toIso8601String().substring(0, 10),
        'durationMonths': durationMonths,
        'rent': rent,
        'deposit': deposit,
        'initialElectricity': initialElectricity,
        'initialWater': initialWater,
        'citizenFront': _file(front),
        'citizenBack': _file(back),
      }),
    );
    return CreateContractResult.fromJson(_map(response));
  });

  Future<void> extend(int id, int months) => _guard(() async {
    await _api.dio.post<void>('$_root/$id/extend', data: {'months': months});
  });

  /// Trả về cảnh báo nợ nếu chưa kết thúc được, null nếu đã kết thúc.
  Future<UnpaidWarning?> end(int id, {required bool confirmUnpaid}) => _guard(() async {
    try {
      await _api.dio.post<void>('$_root/$id/end', data: {'confirmUnpaid': confirmUnpaid});
      return null;
    } on DioException catch (error) {
      final body = error.response?.data;
      final data = body is Map<String, dynamic> ? body['data'] : null;
      if (error.response?.statusCode == 409 && data is Map<String, dynamic>) {
        return UnpaidWarning(count: data['unpaidCount'] as int, total: data['unpaidTotal'] as num);
      }
      rethrow;
    }
  });

  Future<void> addMember(
    int id, {
    required String fullName,
    required String citizenId,
    required String phone,
    PickedImage? front,
    PickedImage? back,
  }) => _guard(() async {
    await _api.dio.post<void>(
      '$_root/$id/members',
      data: FormData.fromMap({
        'fullName': fullName,
        'citizenId': citizenId,
        'phone': phone,
        if (front != null) 'citizenFront': _file(front),
        if (back != null) 'citizenBack': _file(back),
      }),
    );
  });

  Future<void> removeMember(int id, int memberId) => _guard(() async {
    await _api.dio.delete<void>('$_root/$id/members/$memberId');
  });

  /// Ảnh CCCD không có link công khai nên phải tải bằng Dio (có kèm JWT).
  Future<Uint8List> getCitizenImage(int id, {int? memberId, required bool front}) => _guard(() async {
    final owner = memberId == null ? '$_root/$id' : '$_root/$id/members/$memberId';
    final response = await _api.dio.get<List<int>>(
      '$owner/cccd/${front ? 'front' : 'back'}',
      options: Options(responseType: ResponseType.bytes),
    );
    return Uint8List.fromList(response.data ?? const []);
  });

  static MultipartFile _file(PickedImage image) =>
      MultipartFile.fromBytes(image.bytes, filename: image.name);

  static Map<String, dynamic> _map(Response<Map<String, dynamic>> response) =>
      response.data!['data'] as Map<String, dynamic>;

  static List<Map<String, dynamic>> _list(Response<Map<String, dynamic>> response) =>
      (response.data!['data'] as List).cast<Map<String, dynamic>>();

  /// Đổi lỗi Dio thành câu tiếng Việt mà ViewModel hiển thị được ngay.
  static Future<T> _guard<T>(Future<T> Function() action) async {
    try {
      return await action();
    } on DioException catch (error) {
      final body = error.response?.data;
      final message = body is Map<String, dynamic> ? body['message'] : null;
      if (message is String && message.isNotEmpty) throw ContractException(message);
      throw ContractException(switch (error.response?.statusCode) {
        null => 'Không kết nối được máy chủ. Hãy kiểm tra mạng rồi thử lại.',
        401 => 'Phiên đăng nhập đã hết hạn.',
        403 => 'Bạn không có quyền thực hiện thao tác này.',
        413 => 'Ảnh quá lớn, vui lòng chọn ảnh khác.',
        _ => 'Có lỗi xảy ra, vui lòng thử lại.',
      });
    }
  }
}
