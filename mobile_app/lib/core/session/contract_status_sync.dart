import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter/widgets.dart';

import '../constants/api_endpoints.dart';
import 'session_store.dart';

/// Hỏi lại Backend xem khách còn hợp đồng hiệu lực không rồi cập nhật phiên.
/// Phiên đổi thì trang chủ tự ẩn/hiện các mục riêng tư.
Future<void> refreshContractStatus(SessionStore session, Dio dio) async {
  final token = session.token;
  if (token == null || session.role != 'TENANT') return;
  try {
    final response = await dio.get<Map<String, dynamic>>(ApiEndpoints.me);
    final data = response.data?['data'];
    final active = data is Map<String, dynamic> ? data['activeContract'] : null;
    // Trong lúc chờ, người dùng có thể đã đăng xuất hoặc đổi tài khoản.
    if (active is bool && active != session.activeContract && session.token == token) {
      await session.signIn(token, 'TENANT', active);
    }
  } on DioException {
    // Mất mạng thì giữ nguyên; Backend vẫn chặn dữ liệu bằng 403.
  }
}

/// ApiClient gọi khi có lỗi: khách bị 403 có thể là do hợp đồng vừa kết thúc.
Future<void> syncContractOnForbidden(DioException error, SessionStore session, Dio dio) async {
  // Bỏ qua chính API hỏi trạng thái để không gọi lặp vô hạn.
  if (error.response?.statusCode != 403 || error.requestOptions.path == ApiEndpoints.me) return;
  await refreshContractStatus(session, dio);
}

/// Kiểm tra hợp đồng khi mở app, khi quay lại app và mỗi 30 giây lúc app đang mở.
/// Hợp đồng vừa hết thì gọi [onContractEnded] để thoát khỏi mọi màn hình riêng tư.
class ContractStatusWatcher {
  ContractStatusWatcher(this._session, this._dio, {required this.onContractEnded}) {
    _hadContract = _hasContract;
    _session.addListener(_onSessionChanged);
    _lifecycle = AppLifecycleListener(onResume: _start, onHide: _stop);
    _start();
  }

  static const interval = Duration(seconds: 30);

  final SessionStore _session;
  final Dio _dio;
  final VoidCallback onContractEnded;
  late final AppLifecycleListener _lifecycle;
  late bool _hadContract;
  Timer? _timer;

  bool get _hasContract => _session.role == 'TENANT' && _session.activeContract;

  void _start() {
    _stop();
    _refresh();
    _timer = Timer.periodic(interval, (_) => _refresh());
  }

  void _stop() => _timer?.cancel();

  void _refresh() => refreshContractStatus(_session, _dio);

  void _onSessionChanged() {
    final ended = _hadContract && _session.role == 'TENANT' && !_session.activeContract;
    _hadContract = _hasContract;
    if (ended) onContractEnded();
  }

  void dispose() {
    _stop();
    _lifecycle.dispose();
    _session.removeListener(_onSessionChanged);
  }
}
