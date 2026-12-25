import 'package:dio/dio.dart';

/// Đổi lỗi Dio thành câu tiếng Việt hiển thị được ngay. Ưu tiên câu báo lỗi do Backend trả về.
String apiErrorMessage(DioException error) {
  final body = error.response?.data;
  final message = body is Map<String, dynamic> ? body['message'] : null;
  if (message is String && message.isNotEmpty) return message;
  return switch (error.response?.statusCode) {
    null => 'Không kết nối được máy chủ. Hãy kiểm tra mạng rồi thử lại.',
    401 => 'Phiên đăng nhập đã hết hạn.',
    403 => 'Bạn không có quyền thực hiện thao tác này.',
    413 => 'Ảnh quá lớn, vui lòng chọn ảnh khác.',
    _ => 'Có lỗi xảy ra, vui lòng thử lại.',
  };
}
