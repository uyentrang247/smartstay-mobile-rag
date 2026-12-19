import 'package:flutter_test/flutter_test.dart';
import 'package:rental_management_app/app.dart';

void main() {
  testWidgets('App renders root shell cleanly', (WidgetTester tester) async {
    await tester.pumpWidget(const RentalManagementApp());
    expect(find.textContaining('Rental Management Mobile App'), findsOneWidget);
  });
}
