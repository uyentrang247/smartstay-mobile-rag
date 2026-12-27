/// Kiểm tra dữ liệu nhập ngay trên app; Backend vẫn kiểm tra lại toàn bộ.
/// Mỗi hàm trả về null nếu hợp lệ, ngược lại trả về câu báo lỗi.
String? validateName(String? value) {
  final name = (value ?? '').trim();
  if (name.length < 2 || name.length > 100) return 'Họ tên phải từ 2 đến 100 ký tự.';
  return RegExp(r"^[\p{L}\p{M} .'-]+$", unicode: true).hasMatch(name) ? null : 'Họ tên chỉ gồm chữ cái và khoảng trắng.';
}

String? validatePhone(String? value) =>
    RegExp(r'^0[0-9]{9}$').hasMatch((value ?? '').trim()) ? null : 'SĐT phải gồm đúng 10 số, bắt đầu bằng 0.';

String? validateOptionalPhone(String? value) =>
    (value ?? '').trim().isEmpty ? null : validatePhone(value);

String? validateCitizenId(String? value) =>
    RegExp(r'^[0-9]{12}$').hasMatch((value ?? '').trim()) ? null : 'CCCD phải gồm đúng 12 số.';

String? validateEmail(String? value) =>
    RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch((value ?? '').trim()) ? null : 'Email không hợp lệ.';

String? validateDuration(String? value) {
  final months = int.tryParse((value ?? '').trim());
  return months == null || months < 1 || months > 60 ? 'Thời hạn từ 1 đến 60 tháng.' : null;
}

String? validateRent(String? value) =>
    (int.tryParse((value ?? '').trim()) ?? 0) <= 0 ? 'Giá thuê phải lớn hơn 0.' : null;

String? validateNonNegative(String? value) =>
    (int.tryParse((value ?? '').trim()) ?? -1) < 0 ? 'Vui lòng nhập số từ 0 trở lên.' : null;

String formatMoney(num value) {
  final digits = value.round().toString();
  return '${digits.replaceAllMapped(RegExp(r'(\d)(?=(\d{3})+$)'), (m) => '${m[1]}.')} đ';
}

String formatDate(DateTime date) =>
    '${date.day.toString().padLeft(2, '0')}/${date.month.toString().padLeft(2, '0')}/${date.year}';
