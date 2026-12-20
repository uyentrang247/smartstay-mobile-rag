import 'package:flutter/foundation.dart';
import '../../../core/session/session_store.dart';
import '../repositories/auth_repository.dart';

class AuthViewModel extends ChangeNotifier {
  AuthViewModel(this._repository, this._session);
  final AuthRepository _repository;
  final SessionStore _session;
  bool isLoading = false;
  String? errorMessage;
  Map<String, dynamic>? profile;

  Future<bool> login(String identifier, String password) async {
    if (identifier.trim().isEmpty || password.isEmpty) {
      errorMessage = 'Vui lòng nhập tài khoản và mật khẩu.';
      notifyListeners();
      return false;
    }
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await _repository.login(identifier.trim(), password);
      if (result.token.isEmpty || !{'LANDLORD', 'TENANT'}.contains(result.role)) {
        throw const FormatException('Phản hồi đăng nhập không hợp lệ.');
      }
      await _session.signIn(result.token, result.role, result.activeContract);
      return true;
    } catch (_) {
      errorMessage = 'Không thể đăng nhập. Hãy kiểm tra tài khoản hoặc kết nối.';
      return false;
    } finally {
      isLoading = false;
      notifyListeners();
    }
  }

  Future<void> loadProfile() async {
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      profile = await _repository.getProfile();
    } catch (_) {
      errorMessage = 'Không thể tải hồ sơ.';
    } finally {
      isLoading = false;
      notifyListeners();
    }
  }

  Future<bool> changePassword(String currentPassword, String newPassword) async {
    if (currentPassword.isEmpty || newPassword.length < 8) {
      errorMessage = 'Mật khẩu mới cần ít nhất 8 ký tự.';
      notifyListeners();
      return false;
    }
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      await _repository.changePassword(currentPassword, newPassword);
      return true;
    } catch (_) {
      errorMessage = 'Không thể đổi mật khẩu.';
      return false;
    } finally {
      isLoading = false;
      notifyListeners();
    }
  }
}
