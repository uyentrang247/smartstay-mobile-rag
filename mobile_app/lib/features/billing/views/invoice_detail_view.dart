import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../core/services/qr_saver_service.dart';
import '../../../core/session/session_store.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../models/billing_models.dart';
import '../viewmodels/invoice_detail_viewmodel.dart';
import '../widgets/vietqr_card.dart';

class InvoiceDetailView extends StatefulWidget {
  const InvoiceDetailView({super.key, this.qrSaver});

  final QrSaverService? qrSaver;

  @override
  State<InvoiceDetailView> createState() => _InvoiceDetailViewState();
}

class _InvoiceDetailViewState extends State<InvoiceDetailView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<InvoiceDetailViewModel>().load();
    });
  }

  Future<void> _confirmPay(InvoiceDetailViewModel vm, InvoiceDetail inv) async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận đã thu tiền?'),
        content: Text(
          'Xác nhận hóa đơn ${inv.code} (Phòng ${inv.roomCode}) tổng ${formatVnd(inv.total)} đã được thanh toán?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận Đã thu'),
          ),
        ],
      ),
    );
    if (ok != true || !mounted) return;

    final success = await vm.markPaid();
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? 'Đã xác nhận thanh toán hóa đơn ${inv.code}.'
              : (vm.actionError ?? 'Không thể xác nhận thanh toán.'),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<InvoiceDetailViewModel>();
    final isLandlord = context.watch<SessionStore>().role == 'LANDLORD';
    final inv = vm.invoice;

    return Scaffold(
      appBar: AppBar(
        title: Text(inv == null ? 'Chi tiết hóa đơn' : inv.code),
      ),
      body: vm.isLoading && inv == null
          ? const LoadingView(message: 'Đang tải chi tiết hóa đơn...')
          : vm.errorMessage != null
              ? ErrorRetryView(message: vm.errorMessage!, onRetry: vm.load)
              : inv == null
                  ? const SizedBox.shrink()
                  : ListView(
                      padding: const EdgeInsets.all(16),
                      children: [
                        Card(
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  children: [
                                    Expanded(
                                      child: Text(
                                        'Phòng ${inv.roomCode} · ${formatPeriod(inv.month, inv.year)}',
                                        style: Theme.of(context)
                                            .textTheme
                                            .titleMedium
                                            ?.copyWith(fontWeight: FontWeight.bold),
                                      ),
                                    ),
                                    Chip(
                                      label: Text(inv.isPaid ? 'Đã thu' : 'Chưa thu'),
                                      backgroundColor: inv.isPaid
                                          ? const Color(0xFFE3F5EE)
                                          : const Color(0xFFFFF4E5),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 6),
                                Text('${inv.hostelName} · Tầng ${inv.floor}'),
                                Text('Khách thuê: ${inv.tenantName} (${inv.tenantPhone})'),
                                if (inv.paidAt != null)
                                  Text('Thanh toán lúc: ${formatDateTime(inv.paidAt!)}'),
                                const Divider(height: 24),
                                _LineRow('Tiền phòng', formatVnd(inv.roomRent)),
                                _LineRow(
                                  'Điện (${inv.oldElectricity} → ${inv.newElectricity} = ${inv.electricityUsage} kWh)',
                                  formatVnd(inv.electricityAmount),
                                ),
                                _LineRow(
                                  'Nước (${inv.oldWater} → ${inv.newWater} = ${inv.waterUsage} m³)',
                                  formatVnd(inv.waterAmount),
                                ),
                                _LineRow('Phí dịch vụ', formatVnd(inv.serviceFee)),
                                const Divider(height: 20),
                                Row(
                                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                  children: [
                                    const Text(
                                      'Tổng cộng',
                                      style: TextStyle(
                                        fontSize: 16,
                                        fontWeight: FontWeight.bold,
                                      ),
                                    ),
                                    Text(
                                      formatVnd(inv.total),
                                      style: const TextStyle(
                                        fontSize: 18,
                                        fontWeight: FontWeight.bold,
                                        color: Color(0xFF087766),
                                      ),
                                    ),
                                  ],
                                ),
                              ],
                            ),
                          ),
                        ),
                        const SizedBox(height: 12),
                        VietQrCard(
                          vietQr: inv.vietQr,
                          invoiceCode: inv.code,
                          isPaid: inv.isPaid,
                          qrSaver: widget.qrSaver,
                        ),
                        if (isLandlord && !inv.isPaid) ...[
                          const SizedBox(height: 16),
                          FilledButton.icon(
                            onPressed: vm.isPaying
                                ? null
                                : () => _confirmPay(vm, inv),
                            icon: const Icon(Icons.check_circle_outline),
                            label: Text(
                              vm.isPaying
                                  ? 'Đang xác nhận...'
                                  : 'Xác nhận Đã thu',
                            ),
                          ),
                        ],
                      ],
                    ),
    );
  }
}

class _LineRow extends StatelessWidget {
  const _LineRow(this.label, this.value);
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(child: Text(label)),
          const SizedBox(width: 8),
          Text(value, style: const TextStyle(fontWeight: FontWeight.w600)),
        ],
      ),
    );
  }
}