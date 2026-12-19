class AppConfig {
  /// Máy ảo Android dùng 10.0.2.2 để gọi localhost trên máy tính.
  /// Khi chạy máy thật qua Wi-Fi LAN, đổi sang IP LAN (VD: http://192.168.1.10:5000).
  static const String baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://10.0.2.2:5000',
  );

  static const Duration connectTimeout = Duration(seconds: 15);
  static const Duration receiveTimeout = Duration(seconds: 30);
}
