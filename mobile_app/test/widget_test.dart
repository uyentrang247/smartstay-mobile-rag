import 'package:flutter_test/flutter_test.dart';
import 'package:rental_management_app/app.dart';
import 'package:rental_management_app/core/session/session_store.dart';

void main() {
  testWidgets('App renders root shell cleanly', (WidgetTester tester) async {
    await tester.pumpWidget(RentalManagementApp(session: SessionStore()));
    expect(find.textContaining('Trang chủ Tìm phòng'), findsOneWidget);
  });
}
