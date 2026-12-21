import 'package:flutter/widgets.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/network/api_client.dart';
import '../../core/services/media_service.dart';
import '../../core/session/session_store.dart';
import 'repositories/contract_repository.dart';
import 'viewmodels/contract_detail_viewmodel.dart';
import 'viewmodels/contract_list_viewmodel.dart';
import 'viewmodels/create_contract_viewmodel.dart';
import 'views/contract_detail_view.dart';
import 'views/contract_list_view.dart';
import 'views/create_contract_view.dart';

ContractRepository _repository(BuildContext context) => ContractRepository(ApiClient(context.read<SessionStore>()));

/// Mọi route của Hợp đồng nằm ở đây để app_router.dart chỉ cần thêm một dòng.
final contractRoutes = [
  GoRoute(
    path: '/contracts',
    redirect: (context, state) {
      final session = context.read<SessionStore>();
      if (!session.isLoggedIn) return '/login';
      return session.role == 'LANDLORD' || session.activeContract ? null : '/';
    },
    builder: (context, state) => ChangeNotifierProvider(
      create: (context) => ContractListViewModel(_repository(context)),
      child: const ContractListView(),
    ),
    routes: [
      GoRoute(
        path: 'new',
        redirect: (context, state) => context.read<SessionStore>().role == 'LANDLORD' ? null : '/contracts',
        builder: (context, state) => ChangeNotifierProvider(
          create: (context) => CreateContractViewModel(_repository(context), MediaService()),
          child: const CreateContractView(),
        ),
      ),
      GoRoute(
        path: ':id',
        redirect: (context, state) => int.tryParse(state.pathParameters['id']!) == null ? '/contracts' : null,
        builder: (context, state) => ChangeNotifierProvider(
          create: (context) => ContractDetailViewModel(
            _repository(context),
            MediaService(),
            int.parse(state.pathParameters['id']!),
          ),
          child: const ContractDetailView(),
        ),
      ),
    ],
  ),
];
