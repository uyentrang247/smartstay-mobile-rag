import 'package:flutter/material.dart';
import 'core/theme/app_theme.dart';
import 'package:provider/provider.dart';
import 'core/session/contract_status_sync.dart';
import 'core/session/session_store.dart';
import 'core/network/api_client.dart';
import 'core/router/app_router.dart';
import 'features/auth/repositories/auth_repository.dart';
import 'features/auth/viewmodels/auth_viewmodel.dart';
import 'features/discovery/repositories/discovery_repository.dart';
import 'features/discovery/viewmodels/discovery_viewmodel.dart';
import 'features/hostel_management/repositories/hostel_management_repository.dart';
import 'features/hostel_management/viewmodels/hostel_management_viewmodel.dart';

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
      Provider(
        lazy: false,
        create: (_) => ContractStatusWatcher(widget.session, api.dio, onContractEnded: () => router.go('/')),
        dispose: (_, watcher) => watcher.dispose(),
      ),
      ChangeNotifierProvider(create: (_) => AuthViewModel(AuthRepository(api), widget.session)),
      ChangeNotifierProvider(create: (_) => DiscoveryViewModel(DiscoveryRepository(api))),
      ChangeNotifierProvider(
        create: (_) => HostelManagementViewModel(HostelManagementRepository(api)),
      ),
    ], child: MaterialApp.router(
      title: 'Quản Lý Phòng Trọ AI',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      routerConfig: router,
    ));
  }
}
