import 'package:flutter/material.dart';
import 'app.dart';
import 'core/session/session_store.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final session = SessionStore();
  await session.restore();
  runApp(RentalManagementApp(session: session));
}
