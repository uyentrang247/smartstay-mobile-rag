import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../models/billing_models.dart';
import '../viewmodels/meter_reading_viewmodel.dart';

class MeterReadingView extends StatefulWidget {
  const MeterReadingView({super.key});

  @override
  State<MeterReadingView> createState() => _MeterReadingViewState();
}

class _MeterReadingViewState extends State<MeterReadingView> {
  final _formKey = GlobalKey<FormState>();
  final _elecCtrl = TextEditingController();
  final _waterCtrl = TextEditingController();
  int? _syncedContractId;
  int? _syncedMonth;
  int? _syncedYear;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<MeterReadingViewModel>().load();
    });
  }

  @override
  void dispose() {
    _elecCtrl.dispose();
    _waterCtrl.dispose();
    super.dispose();
  }

  void _syncInputs(MeterReadingViewModel vm) {
    final item = vm.selectedItem;
    if (item == null) return;
    if (_syncedContractId == item.contractId &&
        _syncedMonth == vm.month &&
        _syncedYear == vm.year) {
      return;
    }
    _syncedContractId = item.contractId;
    _syncedMonth = vm.month;
    _syncedYear = vm.year;
    _elecCtrl.text = (item.newElectricity ?? item.oldElectricity).toString();
    _waterCtrl.text = (item.newWater ?? item.oldWater).toString();
  }

  Future<void> _save(MeterReadingViewModel vm) async {
    FocusScope.of(context).unfocus();
    if (!_formKey.currentState!.validate()) return;

    final ok = await vm.saveCurrentReading(
      newElectricity: int.parse(_elecCtrl.text.trim()),
      newWater: int.parse(_waterCtrl.text.trim()),
    );
    if (!mounted) return;

    if (ok) {
      _syncedContractId = null; // ép đồng bộ sang phòng kế tiếp vừa nhảy tới
      setState(() {});
      if (vm.actionMessage != null) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(vm.actionMessage!)),
        );
      }
    } else if (vm.actionError != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.actionError!)),
      );
    }
  }

  Future<void> _generateSingle(MeterReadingViewModel vm) async {
    final created = await vm.generateInvoiceForSelected();
    if (!mounted) return;
    if (created != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.actionMessage ?? 'Đã xuất hóa đơn.')),
      );
    } else if (vm.actionError != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.actionError!)),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<MeterReadingViewModel>();
    _syncInputs(vm);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Ghi chỉ số điện nước'),
        actions: [
          IconButton(
            tooltip: 'Danh sách hóa đơn',
            onPressed: () => context.push('/billing/invoices'),
            icon: const Icon(Icons.receipt_long_outlined),
          ),
        ],
      ),
      body: Column(
        children: [
          _MonthSwitcher(
            month: vm.month,
            year: vm.year,
            subtitle: vm.items.isEmpty
                ? null
                : 'Đã ghi ${vm.recordedCount}/${vm.items.length} phòng',
            onPrev: vm.isLoading ? null : vm.previousMonth,
            onNext: vm.isLoading ? null : vm.nextMonth,
          ),
          Expanded(child: _buildBody(vm)),
        ],
      ),
    );
  }

  Widget _buildBody(MeterReadingViewModel vm) {
    if (vm.isLoading && vm.items.isEmpty) {
      return const LoadingView(message: 'Đang tải danh sách phòng...');
    }
    if (vm.errorMessage != null) {
      return ErrorRetryView(message: vm.errorMessage!, onRetry: vm.load);
    }
    if (vm.items.isEmpty) {
      return const EmptyStateView(
        icon: Icons.electric_meter_outlined,
        title: 'Chưa có phòng đang thuê',
        message: 'Chỉ các phòng đang có hợp đồng hiệu lực mới cần ghi điện nước.',
      );
    }

    final current = vm.selectedItem!;
    final newElec = int.tryParse(_elecCtrl.text.trim()) ?? current.oldElectricity;
    final newWater = int.tryParse(_waterCtrl.text.trim()) ?? current.oldWater;
    final elecUsage = (newElec - current.oldElectricity).clamp(0, 999999);
    final waterUsage = (newWater - current.oldWater).clamp(0, 999999);
    final previewTotal = current.roomRent +
        elecUsage * current.electricityPrice +
        waterUsage * current.waterPrice +
        current.serviceFee;

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(
            children: vm.items.map((item) {
              final selected = item.contractId == current.contractId;
              return Padding(
                padding: const EdgeInsets.only(right: 8),
                child: ChoiceChip(
                  avatar: Icon(
                    item.isRecorded
                        ? Icons.check_circle
                        : Icons.radio_button_unchecked,
                    size: 16,
                    color: item.isRecorded ? Colors.green : Colors.orange,
                  ),
                  label: Text('P.${item.roomCode}'),
                  selected: selected,
                  onSelected: (_) {
                    vm.selectContract(item.contractId);
                    _syncedContractId = null;
                    setState(() {});
                  },
                ),
              );
            }).toList(),
          ),
        ),
        const SizedBox(height: 12),
        Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Form(
              key: _formKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          'Phòng ${current.roomCode} · Tầng ${current.floor}',
                          style: Theme.of(context)
                              .textTheme
                              .titleMedium
                              ?.copyWith(fontWeight: FontWeight.bold),
                        ),
                      ),
                      if (current.hasInvoice)
                        Chip(
                          label: Text(current.isPaid ? 'Đã thu' : 'Chưa thu'),
                          visualDensity: VisualDensity.compact,
                        ),
                    ],
                  ),
                  Text('Khách thuê: ${current.tenantName} (${current.tenantPhone})'),
                  const Divider(height: 24),
                  if (!current.canEdit)
                    Container(
                      padding: const EdgeInsets.all(10),
                      margin: const EdgeInsets.only(bottom: 12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFFFF4E5),
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: Text(
                        current.editLockReason ??
                            'Hóa đơn kỳ này đã thanh toán, không thể sửa chỉ số điện nước.',
                        style: const TextStyle(color: Color(0xFF9A3412)),
                      ),
                    )
                  else if (current.hasInvoice)
                    Container(
                      padding: const EdgeInsets.all(10),
                      margin: const EdgeInsets.only(bottom: 12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFE3F5EE),
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: Text(
                        'Đã có hóa đơn ${current.invoiceCode} (Chưa thu). Sửa chỉ số sẽ tự động tính lại tổng tiền.',
                        style: const TextStyle(color: Color(0xFF0A7C59)),
                      ),
                    ),
                  Text(
                    'Điện (số cũ: ${current.oldElectricity} kWh · ${formatVnd(current.electricityPrice)}/kWh)',
                    style: const TextStyle(fontWeight: FontWeight.w600),
                  ),
                  const SizedBox(height: 8),
                  TextFormField(
                    controller: _elecCtrl,
                    enabled: current.canEdit && !vm.isSaving,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                      labelText: 'Chỉ số điện mới (kWh)',
                    ),
                    onChanged: (_) => setState(() {}),
                    validator: (v) {
                      final val = int.tryParse((v ?? '').trim());
                      if (val == null) return 'Vui lòng nhập số nguyên.';
                      if (val < current.oldElectricity) {
                        return 'Số điện mới phải >= ${current.oldElectricity}.';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 16),
                  Text(
                    'Nước (số cũ: ${current.oldWater} m³ · ${formatVnd(current.waterPrice)}/m³)',
                    style: const TextStyle(fontWeight: FontWeight.w600),
                  ),
                  const SizedBox(height: 8),
                  TextFormField(
                    controller: _waterCtrl,
                    enabled: current.canEdit && !vm.isSaving,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                      labelText: 'Chỉ số nước mới (m³)',
                    ),
                    onChanged: (_) => setState(() {}),
                    validator: (v) {
                      final val = int.tryParse((v ?? '').trim());
                      if (val == null) return 'Vui lòng nhập số nguyên.';
                      if (val < current.oldWater) {
                        return 'Số nước mới phải >= ${current.oldWater}.';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 16),
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: const Color(0xFFF4F8F7),
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('Tiền phòng: ${formatVnd(current.roomRent)}'),
                        Text(
                          'Tiền điện ($elecUsage kWh): ${formatVnd(elecUsage * current.electricityPrice)}',
                        ),
                        Text(
                          'Tiền nước ($waterUsage m³): ${formatVnd(waterUsage * current.waterPrice)}',
                        ),
                        Text('Phí dịch vụ: ${formatVnd(current.serviceFee)}'),
                        const Divider(),
                        Text(
                          'Tạm tính: ${formatVnd(previewTotal)}',
                          style: const TextStyle(
                            fontWeight: FontWeight.bold,
                            fontSize: 16,
                            color: Color(0xFF087766),
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 16),
                  FilledButton.icon(
                    onPressed: current.canEdit && !vm.isSaving
                        ? () => _save(vm)
                        : null,
                    icon: const Icon(Icons.save_outlined),
                    label: Text(
                      vm.isSaving
                          ? 'Đang lưu...'
                          : 'Lưu chỉ số & qua phòng kế',
                    ),
                  ),
                  const SizedBox(height: 8),
                  if (current.hasInvoice)
                    OutlinedButton.icon(
                      onPressed: () =>
                          context.push('/billing/invoices/${current.invoiceId}'),
                      icon: const Icon(Icons.receipt_outlined),
                      label: Text('Xem hóa đơn ${current.invoiceCode}'),
                    )
                  else if (current.isRecorded)
                    OutlinedButton.icon(
                      onPressed: vm.isSaving ? null : () => _generateSingle(vm),
                      icon: const Icon(Icons.add_card_outlined),
                      label: const Text('Xuất hóa đơn cho phòng này'),
                    ),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _MonthSwitcher extends StatelessWidget {
  const _MonthSwitcher({
    required this.month,
    required this.year,
    required this.onPrev,
    required this.onNext,
    this.subtitle,
  });

  final int month;
  final int year;
  final String? subtitle;
  final VoidCallback? onPrev;
  final VoidCallback? onNext;

  @override
  Widget build(BuildContext context) {
    return Container(
      color: Colors.white,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      child: Row(
        children: [
          IconButton(onPressed: onPrev, icon: const Icon(Icons.chevron_left)),
          Expanded(
            child: Column(
              children: [
                Text(
                  formatPeriod(month, year),
                  style: const TextStyle(
                    fontWeight: FontWeight.bold,
                    fontSize: 16,
                  ),
                ),
                if (subtitle != null)
                  Text(
                    subtitle!,
                    style: Theme.of(context).textTheme.bodySmall,
                  ),
              ],
            ),
          ),
          IconButton(onPressed: onNext, icon: const Icon(Icons.chevron_right)),
        ],
      ),
    );
  }
}