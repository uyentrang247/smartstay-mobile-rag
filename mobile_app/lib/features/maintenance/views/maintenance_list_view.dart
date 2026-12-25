import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/session/session_store.dart';
import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../models/maintenance.dart';
import '../viewmodels/maintenance_list_viewmodel.dart';
import '../widgets/maintenance_status_chip.dart';

class MaintenanceListView extends StatefulWidget {
  const MaintenanceListView({super.key});
  @override
  State<MaintenanceListView> createState() => _MaintenanceListViewState();
}

class _MaintenanceListViewState extends State<MaintenanceListView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<MaintenanceListViewModel>().load();
    });
  }

  Future<void> _open(String location) async {
    await context.push(location);
    // Quay lại từ màn chi tiết/tạo mới thì trạng thái phiếu có thể đã đổi.
    if (mounted) await context.read<MaintenanceListViewModel>().load();
  }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<MaintenanceListViewModel>();
    final isLandlord = context.watch<SessionStore>().role == 'LANDLORD';
    return Scaffold(
      appBar: AppBar(title: const Text('Báo hỏng')),
      floatingActionButton: isLandlord
          ? null
          : FloatingActionButton.extended(
              onPressed: () => _open('/maintenance/new'),
              icon: const Icon(Icons.add),
              label: const Text('Gửi báo hỏng'),
            ),
      body: Column(
        children: [
          SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
            child: Row(
              children: [
                for (final entry in {null: 'Tất cả', ...maintenanceStatuses}.entries)
                  Padding(
                    padding: const EdgeInsets.only(right: 8),
                    child: ChoiceChip(
                      label: Text(entry.value),
                      selected: model.status == entry.key,
                      onSelected: (_) => context.read<MaintenanceListViewModel>().changeStatus(entry.key),
                    ),
                  ),
              ],
            ),
          ),
          Expanded(child: _buildBody(model, isLandlord)),
        ],
      ),
    );
  }

  Widget _buildBody(MaintenanceListViewModel model, bool isLandlord) {
    if (model.errorMessage != null) return ErrorRetryView(message: model.errorMessage!, onRetry: model.load);
    if (model.isLoading && model.tickets.isEmpty) return const LoadingView();
    return RefreshIndicator(
      onRefresh: model.load,
      child: model.tickets.isEmpty
          ? ListView(
              children: const [
                SizedBox(height: 80),
                EmptyStateView(message: 'Chưa có phiếu báo hỏng nào.', icon: Icons.build_outlined),
              ],
            )
          : ListView.separated(
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
              itemCount: model.tickets.length,
              separatorBuilder: (_, _) => const SizedBox(height: 8),
              itemBuilder: (_, index) => _TicketCard(
                ticket: model.tickets[index],
                showTenant: isLandlord,
                onTap: () => _open('/maintenance/${model.tickets[index].id}'),
              ),
            ),
    );
  }
}

class _TicketCard extends StatelessWidget {
  const _TicketCard({required this.ticket, required this.showTenant, required this.onTap});
  final MaintenanceSummary ticket;
  final bool showTenant;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final category = maintenanceCategories[ticket.category] ?? ticket.category;
    final small = Theme.of(context).textTheme.bodySmall;
    return Card(
      margin: EdgeInsets.zero,
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      showTenant ? 'Phòng ${ticket.roomCode} · $category' : category,
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                  ),
                  const SizedBox(width: 8),
                  MaintenanceStatusChip(status: ticket.status),
                ],
              ),
              const SizedBox(height: 6),
              Text(ticket.description, maxLines: 2, overflow: TextOverflow.ellipsis),
              const SizedBox(height: 6),
              Text(
                [
                  if (showTenant) ticket.tenantName,
                  formatDateTime(ticket.createdAt),
                  if (ticket.imageCount > 0) '${ticket.imageCount} ảnh',
                ].join(' · '),
                style: small,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
