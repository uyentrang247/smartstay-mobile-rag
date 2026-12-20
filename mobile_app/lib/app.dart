import 'package:flutter/material.dart';
import 'core/theme/app_theme.dart';
import 'package:provider/provider.dart';
import 'core/session/session_store.dart';
import 'core/network/api_client.dart';
import 'core/router/app_router.dart';
import 'features/auth/repositories/auth_repository.dart';
import 'features/auth/viewmodels/auth_viewmodel.dart';

class RentalManagementApp extends StatefulWidget {
  const RentalManagementApp({super.key, required this.session});
  final SessionStore session;
  @override
  State<RentalManagementApp> createState() => _RentalManagementAppState();
}

class _RentalManagementAppState extends State<RentalManagementApp> {
  late final router = createAppRouter(widget.session);
  late final api = ApiClient(widget.session);
  @override
  void dispose() { router.dispose(); super.dispose(); }

  @override
  Widget build(BuildContext context) {
    return MultiProvider(providers: [
      ChangeNotifierProvider.value(value: widget.session),
      ChangeNotifierProvider(create: (_) => AuthViewModel(AuthRepository(api), widget.session)),
    ], child: MaterialApp.router(
      title: 'Quản Lý Phòng Trọ AI',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      routerConfig: router,
    ));
  }
}
