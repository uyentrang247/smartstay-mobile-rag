import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../models/auth_session.dart';

class AuthRepository {
  AuthRepository(this._api);
  final ApiClient _api;

  Future<AuthSession> login(String identifier, String password) async {
    final response = await _api.dio.post<Map<String, dynamic>>(
      ApiEndpoints.login,
      data: {'identifier': identifier, 'password': password},
    );
    return AuthSession.fromJson(response.data ?? {});
  }

  Future<Map<String, dynamic>> getProfile() async {
    final response = await _api.dio.get<Map<String, dynamic>>(ApiEndpoints.me);
    final data = response.data ?? {};
    return data['data'] is Map<String, dynamic>
        ? data['data'] as Map<String, dynamic>
        : data;
  }

  Future<void> changePassword(
    String currentPassword,
    String newPassword,
  ) async {
    await _api.dio.post<void>(
      ApiEndpoints.changePassword,
      data: {'currentPassword': currentPassword, 'newPassword': newPassword},
    );
  }

  Future<Map<String, dynamic>> updateProfile(
    String fullName,
    String email,
  ) async {
    final response = await _api.dio.put<Map<String, dynamic>>(
      ApiEndpoints.me,
      data: {'fullName': fullName, 'email': email},
    );
    return response.data!['data'] as Map<String, dynamic>;
  }
}
