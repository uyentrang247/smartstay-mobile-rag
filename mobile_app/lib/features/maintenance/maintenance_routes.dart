import 'package:flutter/widgets.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/network/api_client.dart';
import '../../core/services/media_service.dart';
import '../../core/session/session_store.dart';
import 'repositories/maintenance_repository.dart';
import 'viewmodels/create_maintenance_viewmodel.dart';
import 'viewmodels/maintenance_detail_viewmodel.dart';
import 'viewmodels/maintenance_list_viewmodel.dart';
import 'views/create_maintenance_view.dart';
import 'views/maintenance_detail_view.dart';
import 'views/maintenance_list_view.dart';

MaintenanceRepository _repository(BuildContext context) =>
    MaintenanceRepository(ApiClient(context.read<SessionStore>()));

/// Chuông thông báo mở thẳng một phiếu bằng đường dẫn `/maintenance/{targetId}`.
final maintenanceRoutes = [
  GoRoute(
    path: '/maintenance',
    redirect: (context, state) {
      final session = context.read<SessionStore>();
      if (!session.isLoggedIn) return '/login';
      return session.role == 'LANDLORD' || session.activeContract ? null : '/';
    },
    builder: (context, state) => ChangeNotifierProvider(
      create: (context) => MaintenanceListViewModel(_repository(context)),
      child: const MaintenanceListView(),
    ),
    routes: [
      GoRoute(
        path: 'new',
        redirect: (context, state) => context.read<SessionStore>().role == 'TENANT' ? null : '/maintenance',
        builder: (context, state) => ChangeNotifierProvider(
          create: (context) => CreateMaintenanceViewModel(_repository(context), MediaService()),
          child: const CreateMaintenanceView(),
        ),
      ),
      GoRoute(
        path: ':id',
        redirect: (context, state) => int.tryParse(state.pathParameters['id']!) == null ? '/maintenance' : null,
        builder: (context, state) => ChangeNotifierProvider(
          create: (context) =>
              MaintenanceDetailViewModel(_repository(context), int.parse(state.pathParameters['id']!)),
          child: const MaintenanceDetailView(),
        ),
      ),
    ],
  ),
];
