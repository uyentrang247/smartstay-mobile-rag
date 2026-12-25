import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../models/billing_models.dart';
import '../viewmodels/invoice_list_viewmodel.dart';
import '../widgets/bank_account_sheet.dart';

class InvoiceListView extends StatefulWidget {
  const InvoiceListView({super.key});

  @override
  State<InvoiceListView> createState() => _InvoiceListViewState();
}

class _InvoiceListViewState extends State<InvoiceListView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<InvoiceListViewModel>().load();
    });
  }

  Future<void> _openDetail(int id) async {
    await context.push('/billing/invoices/$id');
    if (mounted) await context.read<InvoiceListViewModel>().load();
  }

  Future<void> _generateBatch(InvoiceListViewModel vm) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xuất hóa đơn hàng loạt?'),
        content: Text(
          'Hệ thống sẽ xuất hóa đơn ${formatPeriod(vm.month, vm.year)} cho tất cả phòng đã ghi chỉ số điện nước và chưa có hóa đơn.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xuất ngay'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    await vm.generateBatchForCurrentMonth();
    if (!mounted) return;
    final msg = vm.actionMessage ?? vm.actionError;
    if (msg != null) {
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(msg)));
    }
  }

  Future<void> _openBankSheet(InvoiceListViewModel vm) async {
    final saved = await showBankAccountSheet(context, vm);
    if (saved == true && mounted && vm.actionMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.actionMessage!)),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<InvoiceListViewModel>();

    return Scaffold(
      appBar: AppBar(
        title: Text(vm.isLandlord ? 'Quản lý hóa đơn' : 'Hóa đơn của tôi'),
        actions: [
          if (vm.isLandlord) ...[
            IconButton(
              tooltip: 'Ghi điện nước',
              onPressed: () async {
                await context.push('/billing/meters');
                if (mounted) await vm.load();
              },
              icon: const Icon(Icons.electric_meter_outlined),
            ),
            IconButton(
              tooltip: 'Tài khoản nhận VietQR',
              onPressed: () => _openBankSheet(vm),
              icon: const Icon(Icons.account_balance_outlined),
            ),
          ],
        ],
      ),
      floatingActionButton: vm.isLandlord
          ? FloatingActionButton.extended(
              onPressed: vm.isSubmitting ? null : () => _generateBatch(vm),
              icon: const Icon(Icons.auto_awesome_motion),
              label: Text('Xuất hàng loạt T${vm.month}'),
            )
          : null,
      body: Column(
        children: [
          if (vm.isLandlord)
            Container(
              width: double.infinity,
              color: Colors.white,
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
              child: Row(
                children: [
                  const Icon(Icons.account_balance, size: 18, color: Color(0xFF087766)),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      vm.bankAccount != null
                          ? 'VietQR: ${vm.bankAccount!.bankName} · ${vm.bankAccount!.accountNumber}'
                          : 'Chưa cấu hình STK nhận VietQR',
                      style: Theme.of(context).textTheme.bodySmall,
                    ),
                  ),
                  TextButton(
                    onPressed: () => _openBankSheet(vm),
                    child: Text(vm.bankAccount != null ? 'Đổi STK' : 'Cài đặt'),
                  ),
                ],
              ),
            ),
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 8, 12, 4),
            child: Row(
              children: [
                FilterChip(
                  label: Text(
                    vm.filterByMonth
                        ? formatPeriod(vm.month, vm.year)
                        : 'Tất cả tháng',
                  ),
                  selected: vm.filterByMonth,
                  onSelected: vm.toggleFilterByMonth,
                ),
                const Spacer(),
                IconButton(
                  onPressed: vm.previousMonth,
                  icon: const Icon(Icons.chevron_left),
                  tooltip: 'Tháng trước',
                ),
                Text('T${vm.month}/${vm.year}'),
                IconButton(
                  onPressed: vm.nextMonth,
                  icon: const Icon(Icons.chevron_right),
                  tooltip: 'Tháng sau',
                ),
              ],
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 4, 12, 8),
            child: SegmentedButton<String>(
              segments: const [
                ButtonSegment(value: 'ALL', label: Text('Tất cả')),
                ButtonSegment(value: 'UNPAID', label: Text('Chưa thu')),
                ButtonSegment(value: 'PAID', label: Text('Đã thu')),
              ],
              selected: {vm.statusFilter ?? 'ALL'},
              onSelectionChanged: (values) {
                final v = values.first;
                vm.setStatusFilter(v == 'ALL' ? null : v);
              },
            ),
          ),
          if (vm.isSubmitting) const LinearProgressIndicator(minHeight: 2),
          Expanded(child: _buildList(vm)),
        ],
      ),
    );
  }

  Widget _buildList(InvoiceListViewModel vm) {
    if (vm.isLoading && vm.invoices.isEmpty) {
      return const LoadingView(message: 'Đang tải danh sách hóa đơn...');
    }
    if (vm.errorMessage != null) {
      return ErrorRetryView(message: vm.errorMessage!, onRetry: vm.load);
    }
    if (vm.invoices.isEmpty) {
      return EmptyStateView(
        icon: Icons.receipt_long_outlined,
        title: 'Chưa có hóa đơn',
        message: vm.isLandlord
            ? 'Hãy ghi chỉ số điện nước rồi bấm Xuất hàng loạt.'
            : 'Bạn chưa có hóa đơn nào phù hợp bộ lọc.',
      );
    }

    return RefreshIndicator(
      onRefresh: vm.load,
      child: ListView.separated(
        padding: const EdgeInsets.fromLTRB(12, 4, 12, 96),
        itemCount: vm.invoices.length,
        separatorBuilder: (_, _) => const SizedBox(height: 8),
        itemBuilder: (context, index) {
          final inv = vm.invoices[index];
          return Card(
            margin: EdgeInsets.zero,
            child: ListTile(
              onTap: () => _openDetail(inv.id),
              title: Row(
                children: [
                  Expanded(
                    child: Text(
                      'Phòng ${inv.roomCode} · ${inv.code}',
                      style: const TextStyle(fontWeight: FontWeight.bold),
                    ),
                  ),
                  _StatusBadge(isPaid: inv.isPaid),
                ],
              ),
              subtitle: Padding(
                padding: const EdgeInsets.only(top: 4),
                child: Text(
                  '${formatPeriod(inv.month, inv.year)} · ${inv.tenantName}\n${formatVnd(inv.total)}',
                ),
              ),
              isThreeLine: true,
              trailing: const Icon(Icons.chevron_right),
            ),
          );
        },
      ),
    );
  }
}

class _StatusBadge extends StatelessWidget {
  const _StatusBadge({required this.isPaid});
  final bool isPaid;

  @override
  Widget build(BuildContext context) {
    final color = isPaid ? Colors.green : Colors.orange.shade800;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.14),
        borderRadius: BorderRadius.circular(10),
      ),
      child: Text(
        isPaid ? 'Đã thu' : 'Chưa thu',
        style: TextStyle(
          fontSize: 11,
          fontWeight: FontWeight.w600,
          color: color,
        ),
      ),
    );
  }
}