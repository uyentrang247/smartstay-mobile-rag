import 'dart:async';

import 'package:flutter/foundation.dart';

import '../repositories/notification_repository.dart';

class NotificationViewModel extends ChangeNotifier {
  NotificationViewModel(this.repository);

  final NotificationRepository repository;
  Timer? _timer;
  bool _disposed = false;
  bool _loading = false;
  int unread = 0;

  void start() {
    stop();
    unawaited(refresh());
    _timer = Timer.periodic(
      const Duration(seconds: 12),
      (_) => unawaited(refresh()),
    );
  }

  void stop() => _timer?.cancel();

  Future<void> refresh() async {
    if (_disposed || _loading) return;
    _loading = true;
    try {
      final count = await repository.unreadCount();
      if (!_disposed && unread != count) {
        unread = count;
        notifyListeners();
      }
    } catch (_) {
      // Keep the last count until the next refresh succeeds.
    } finally {
      _loading = false;
    }
  }

  @override
  void dispose() {
    _disposed = true;
    stop();
    super.dispose();
  }
}
