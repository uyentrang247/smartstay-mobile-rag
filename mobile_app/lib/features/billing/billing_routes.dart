import 'package:flutter/widgets.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/network/api_client.dart';
import '../../core/session/session_store.dart';
import 'repositories/billing_repository.dart';
import 'viewmodels/invoice_detail_viewmodel.dart';
import 'viewmodels/invoice_list_viewmodel.dart';
import 'viewmodels/meter_reading_viewmodel.dart';
import 'views/invoice_detail_view.dart';
import 'views/invoice_list_view.dart';
import 'views/meter_reading_view.dart';

BillingRepository _billingRepo(BuildContext context) =>
    HttpBillingRepository(ApiClient(context.read<SessionStore>()));

final billingRoutes = [
  GoRoute(
    path: '/billing/meters',
    redirect: (context, state) {
      final s = context.read<SessionStore>();
      if (!s.isLoggedIn) return '/login';
      return s.role == 'LANDLORD' ? null : '/';
    },
    builder: (context, state) => ChangeNotifierProvider(
      create: (ctx) => MeterReadingViewModel(_billingRepo(ctx)),
      child: const MeterReadingView(),
    ),
  ),
  GoRoute(
    path: '/billing/invoices',
    redirect: (context, state) {
      final s = context.read<SessionStore>();
      if (!s.isLoggedIn) return '/login';
      return s.role == 'LANDLORD' || s.activeContract ? null : '/';
    },
    builder: (context, state) => ChangeNotifierProvider(
      create: (ctx) => InvoiceListViewModel(
        _billingRepo(ctx),
        isLandlord: ctx.read<SessionStore>().role == 'LANDLORD',
      ),
      child: const InvoiceListView(),
    ),
  ),
  GoRoute(
    path: '/billing/invoices/:id',
    redirect: (context, state) {
      final s = context.read<SessionStore>();
      if (!s.isLoggedIn) return '/login';
      if (s.role != 'LANDLORD' && !s.activeContract) return '/';
      return int.tryParse(state.pathParameters['id'] ?? '') == null
          ? '/billing/invoices'
          : null;
    },
    builder: (context, state) => ChangeNotifierProvider(
      create: (ctx) => InvoiceDetailViewModel(
        _billingRepo(ctx),
        int.parse(state.pathParameters['id']!),
      ),
      child: const InvoiceDetailView(),
    ),
  ),
];