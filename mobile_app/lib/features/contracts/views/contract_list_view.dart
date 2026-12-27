import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/session/session_store.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../models/contract.dart';
import '../models/contract_rules.dart';
import '../viewmodels/contract_list_viewmodel.dart';

class ContractListView extends StatefulWidget {
  const ContractListView({super.key});
  @override
  State<ContractListView> createState() => _ContractListViewState();
}

class _ContractListViewState extends State<ContractListView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<ContractListViewModel>().load();
    });
  }

  Future<void> _open(String location) async {
    await context.push(location);
    // Quay lại từ màn chi tiết/tạo mới thì dữ liệu có thể đã đổi.
    if (mounted) await context.read<ContractListViewModel>().load();
  }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<ContractListViewModel>();
    final isLandlord = context.watch<SessionStore>().role == 'LANDLORD';
    return Scaffold(
      appBar: AppBar(
        title: Text(isLandlord ? 'Hợp đồng' : 'Hợp đồng của tôi'),
        actions: [
          TextButton.icon(
            onPressed: () => _open('/maintenance'),
            icon: const Icon(Icons.build_outlined),
            label: const Text('Báo hỏng'),
          ),
        ],
      ),
      floatingActionButton: isLandlord
          ? FloatingActionButton.extended(
              onPressed: () => _open('/contracts/new'),
              icon: const Icon(Icons.add),
              label: const Text('Tạo hợp đồng'),
            )
          : null,
      body: Column(
        children: [
          if (isLandlord)
            Padding(
              padding: const EdgeInsets.all(16),
              child: SegmentedButton<String>(
                segments: const [
                  ButtonSegment(value: 'ACTIVE', label: Text('Đang hiệu lực')),
                  ButtonSegment(value: 'ENDED', label: Text('Đã kết thúc')),
                ],
                selected: {model.status},
                onSelectionChanged: (value) => context.read<ContractListViewModel>().changeStatus(value.first),
              ),
            ),
          Expanded(child: _buildBody(model)),
        ],
      ),
    );
  }

  Widget _buildBody(ContractListViewModel model) {
    if (model.errorMessage != null) return ErrorRetryView(message: model.errorMessage!, onRetry: model.load);
    if (model.isLoading && model.contracts.isEmpty) return const Center(child: CircularProgressIndicator());
    return RefreshIndicator(
      onRefresh: model.load,
      child: model.contracts.isEmpty
          ? ListView(
              children: const [
                SizedBox(height: 120),
                Center(child: Text('Chưa có hợp đồng nào.')),
              ],
            )
          : ListView.separated(
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
              itemCount: model.contracts.length,
              separatorBuilder: (_, _) => const SizedBox(height: 8),
              itemBuilder: (_, index) => _ContractCard(
                contract: model.contracts[index],
                onTap: () => _open('/contracts/${model.contracts[index].id}'),
              ),
            ),
    );
  }
}

class _ContractCard extends StatelessWidget {
  const _ContractCard({required this.contract, required this.onTap});
  final ContractSummary contract;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Card(
    margin: EdgeInsets.zero,
    clipBehavior: Clip.antiAlias,
    child: ListTile(
      onTap: onTap,
      title: Text('Phòng ${contract.roomCode} · ${contract.tenantName}'),
      subtitle: Text(
        '${contract.tenantPhone}\n'
        '${formatDate(contract.startDate)} – ${formatDate(contract.endDate)}${contract.isOverdue ? ' · Quá hạn' : ''}\n'
        '${formatMoney(contract.rent)}/tháng',
      ),
      isThreeLine: true,
      trailing: const Icon(Icons.chevron_right),
    ),
  );
}
