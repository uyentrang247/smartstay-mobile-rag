import 'package:flutter/foundation.dart';

import '../../../core/session/session_store.dart';
import '../repositories/auth_repository.dart';

class AuthViewModel extends ChangeNotifier {
  AuthViewModel(this._repository, this._session) {
    _token = _session.token;
    _session.addListener(_onSessionChanged);
  }
  final AuthRepository _repository;
  final SessionStore _session;
  bool isLoading = false;
  String? errorMessage;
  Map<String, dynamic>? profile;
  String? _token;

  void _onSessionChanged() {
    if (_token == _session.token) return;
    _token = _session.token;
    profile = null;
    errorMessage = null;
    isLoading = false;
    notifyListeners();
  }

  @override
  void dispose() {
    _session.removeListener(_onSessionChanged);
    super.dispose();
  }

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
      if (result.token.isEmpty ||
          !{'LANDLORD', 'TENANT'}.contains(result.role)) {
        throw const FormatException('Phản hồi đăng nhập không hợp lệ.');
      }
      await _session.signIn(result.token, result.role, result.activeContract);
      return true;
    } catch (_) {
      errorMessage =
          'Không thể đăng nhập. Hãy kiểm tra tài khoản hoặc kết nối.';
      return false;
    } finally {
      isLoading = false;
      notifyListeners();
    }
  }

  Future<void> loadProfile() async {
    final token = _session.token;
    if (token == null) return;
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await _repository.getProfile();
      if (_session.token == token) profile = result;
    } catch (_) {
      if (_session.token == token) errorMessage = 'Không thể tải hồ sơ.';
    } finally {
      if (_session.token == token) {
        isLoading = false;
        notifyListeners();
      }
    }
  }

  Future<bool> changePassword(
    String currentPassword,
    String newPassword,
  ) async {
    if (currentPassword.isEmpty || newPassword.length < 6) {
      errorMessage = 'Nhập mật khẩu hiện tại và mật khẩu mới ít nhất 6 ký tự.';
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

  Future<bool> updateProfile(String fullName, String email) async {
    final token = _session.token;
    if (token == null || isLoading) return false;
    isLoading = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await _repository.updateProfile(
        fullName.trim(),
        email.trim(),
      );
      if (_session.token != token) return false;
      profile = result;
      return true;
    } catch (_) {
      if (_session.token == token) errorMessage = 'Không thể cập nhật hồ sơ.';
      return false;
    } finally {
      if (_session.token == token) {
        isLoading = false;
        notifyListeners();
      }
    }
  }
}
