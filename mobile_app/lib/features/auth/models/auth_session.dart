class AuthSession {
  AuthSession({required this.token, required this.role, required this.activeContract});
  final String token;
  final String role;
  final bool activeContract;

  factory AuthSession.fromJson(Map<String, dynamic> json) {
    final payload = json['data'] is Map<String, dynamic>
        ? json['data'] as Map<String, dynamic>
        : json;
    return AuthSession(
      token: (payload['token'] ?? payload['accessToken'] ?? '') as String,
      role: (payload['role'] ?? '') as String,
      activeContract: payload['activeContract'] == true || payload['hasActiveContract'] == true,
    );
  }
}
