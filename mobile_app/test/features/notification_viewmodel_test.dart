import 'package:flutter_test/flutter_test.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/notifications/repositories/notification_repository.dart';
import 'package:rental_management_app/features/notifications/viewmodels/notification_viewmodel.dart';

class _Repository extends NotificationRepository {
  _Repository() : super(ApiClient(SessionStore()));

  int count = 0;

  @override
  Future<int> unreadCount() async => count;
}

void main() {
  testWidgets('polls while active and refreshes immediately on resume', (
    tester,
  ) async {
    final repository = _Repository();
    final model = NotificationViewModel(repository);
    addTearDown(model.dispose);
    model.start();
    await tester.pump();

    repository.count = 1;
    await tester.pump(const Duration(seconds: 12));
    expect(model.unread, 1);

    model.stop();
    repository.count = 2;
    await tester.pump(const Duration(seconds: 12));
    expect(model.unread, 1);

    model.start();
    await tester.pump();
    expect(model.unread, 2);
    model.stop();
  });
}
