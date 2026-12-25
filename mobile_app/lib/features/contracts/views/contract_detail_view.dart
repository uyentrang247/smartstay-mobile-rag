import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../core/session/session_store.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../models/contract.dart';
import '../models/contract_rules.dart';
import '../viewmodels/contract_detail_viewmodel.dart';
import '../widgets/add_member_sheet.dart';
import '../widgets/citizen_image_dialog.dart';

class ContractDetailView extends StatefulWidget {
  const ContractDetailView({super.key});
  @override
  State<ContractDetailView> createState() => _ContractDetailViewState();
}

class _ContractDetailViewState extends State<ContractDetailView> {
  ContractDetailViewModel get _model => context.read<ContractDetailViewModel>();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _model.load();
    });
  }

  void _showMessage(String message) =>
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));

  void _showResult(bool success, String message) {
    if (!mounted) return;
    final error = _model.actionError;
    if (success) {
      _showMessage(message);
    } else if (error != null) {
      _showMessage(error);
    }
  }

  Future<bool> _confirm(String title, String content, String action) async =>
      await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(title),
          content: Text(content),
          actions: [
            TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Hủy')),
            FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(action)),
          ],
        ),
      ) ??
      false;

  Future<void> _extend() async {
    final months = await showDialog<int>(
      context: context,
      builder: (context) => SimpleDialog(
        title: const Text('Gia hạn thêm'),
        children: [
          for (final value in const [1, 3, 6, 12])
            SimpleDialogOption(onPressed: () => Navigator.pop(context, value), child: Text('$value tháng')),
        ],
      ),
    );
    if (months == null || !mounted) return;
    _showResult(await _model.extend(months), 'Đã gia hạn thêm $months tháng.');
  }

  Future<void> _end(ContractDetail contract) async {
    final confirmed = await _confirm(
      'Kết thúc hợp đồng?',
      'Phòng ${contract.roomCode} sẽ về trạng thái Trống và khách mất quyền xem dữ liệu phòng.',
      'Kết thúc',
    );
    if (!confirmed || !mounted) return;
    final warning = await _model.end();
    if (!mounted) return;
    if (warning != null) {
      final endAnyway = await _confirm(
        'Khách còn nợ',
        'Còn ${warning.count} hóa đơn chưa thu, tổng ${formatMoney(warning.total)}. Vẫn kết thúc hợp đồng?',
        'Vẫn kết thúc',
      );
      if (!endAnyway || !mounted) return;
      await _model.end(confirmUnpaid: true);
      if (!mounted) return;
    }
    _showResult(_model.actionError == null, 'Đã kết thúc hợp đồng.');
  }

  Future<void> _addMember() async {
    final added = await showAddMemberSheet(context, _model);
    if (added == true && mounted) _showMessage('Đã thêm người ở ghép.');
  }

  Future<void> _removeMember(ContractMember member) async {
    final confirmed = await _confirm(
      'Xóa người ở ghép?',
      '${member.fullName} sẽ bị xóa khỏi hợp đồng, kèm ảnh CCCD.',
      'Xóa',
    );
    if (!confirmed || !mounted) return;
    _showResult(await _model.removeMember(member.id), 'Đã xóa người ở ghép.');
  }

  void _openImage(String title, {int? memberId, required bool front}) =>
      showCitizenImage(context, title: title, image: _model.loadCitizenImage(memberId: memberId, front: front));

  @override
  Widget build(BuildContext context) {
    final model = context.watch<ContractDetailViewModel>();
    final contract = model.contract;
    final isLandlord = context.watch<SessionStore>().role == 'LANDLORD';
    return Scaffold(
      appBar: AppBar(title: Text(contract == null ? 'Chi tiết hợp đồng' : 'Phòng ${contract.roomCode}')),
      body: model.errorMessage != null
          ? ErrorRetryView(message: model.errorMessage!, onRetry: model.load)
          : contract == null
          ? const Center(child: CircularProgressIndicator())
          : _buildContent(model, contract, canEdit: isLandlord && contract.isActive),
    );
  }

  Widget _buildContent(ContractDetailViewModel model, ContractDetail contract, {required bool canEdit}) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        if (model.isLoading || model.isSaving) const LinearProgressIndicator(),
        _Section(
          title: 'Hợp đồng',
          children: [
            _Row('Trạng thái', contract.isActive ? 'Đang hiệu lực' : 'Đã kết thúc'),
            _Row('Khu trọ', contract.hostelName),
            _Row('Phòng', '${contract.roomCode} (tầng ${contract.floor})'),
            _Row('Thời hạn', '${formatDate(contract.startDate)} – ${formatDate(contract.endDate)}'),
            _Row('Giá thuê', '${formatMoney(contract.rent)}/tháng'),
            _Row('Tiền cọc', formatMoney(contract.deposit)),
            _Row('Điện ban đầu', '${contract.initialElectricity} kWh'),
            _Row('Nước ban đầu', '${contract.initialWater} m³'),
          ],
        ),
        _Section(
          title: 'Người thuê',
          children: [
            _Row('Họ tên', contract.tenantName),
            _Row('SĐT', contract.tenantPhone),
            _Row('Email', contract.tenantEmail),
            _Row('CCCD', contract.citizenId.isEmpty ? 'Chưa có' : contract.citizenId),
            if (contract.hasFrontImage || contract.hasBackImage)
              Wrap(
                spacing: 8,
                children: [
                  if (contract.hasFrontImage)
                    OutlinedButton(
                      onPressed: () => _openImage('CCCD mặt trước', front: true),
                      child: const Text('Xem mặt trước'),
                    ),
                  if (contract.hasBackImage)
                    OutlinedButton(
                      onPressed: () => _openImage('CCCD mặt sau', front: false),
                      child: const Text('Xem mặt sau'),
                    ),
                ],
              ),
          ],
        ),
        _Section(
          title: 'Người ở ghép (${contract.occupants}/${contract.capacity} người)',
          children: [
            if (contract.members.isEmpty) const Text('Chưa có người ở ghép.'),
            for (final member in contract.members) _buildMember(member, canEdit: canEdit, isSaving: model.isSaving),
            if (canEdit)
              TextButton.icon(
                onPressed: contract.isFull || model.isSaving ? null : _addMember,
                icon: const Icon(Icons.person_add_alt),
                label: Text(contract.isFull ? 'Phòng đã đủ người' : 'Thêm người ở ghép'),
              ),
          ],
        ),
        if (canEdit) ...[
          FilledButton(onPressed: model.isSaving ? null : _extend, child: const Text('Gia hạn hợp đồng')),
          const SizedBox(height: 8),
          OutlinedButton(
            onPressed: model.isSaving ? null : () => _end(contract),
            style: OutlinedButton.styleFrom(foregroundColor: Theme.of(context).colorScheme.error),
            child: const Text('Kết thúc hợp đồng'),
          ),
        ],
      ],
    );
  }

  Widget _buildMember(ContractMember member, {required bool canEdit, required bool isSaving}) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 4),
    child: Row(
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(member.fullName, style: Theme.of(context).textTheme.bodyLarge),
              Text('CCCD ${member.citizenId}'),
              if (member.phone.isNotEmpty) Text(member.phone),
            ],
          ),
        ),
        if (member.hasFrontImage)
          IconButton(
            tooltip: 'CCCD mặt trước',
            icon: const Icon(Icons.badge_outlined),
            onPressed: () => _openImage('CCCD mặt trước', memberId: member.id, front: true),
          ),
        if (member.hasBackImage)
          IconButton(
            tooltip: 'CCCD mặt sau',
            icon: const Icon(Icons.credit_card),
            onPressed: () => _openImage('CCCD mặt sau', memberId: member.id, front: false),
          ),
        if (canEdit)
          IconButton(
            tooltip: 'Xóa ${member.fullName}',
            icon: const Icon(Icons.delete_outline),
            onPressed: isSaving ? null : () => _removeMember(member),
          ),
      ],
    ),
  );
}

class _Section extends StatelessWidget {
  const _Section({required this.title, required this.children});
  final String title;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Card(
    margin: const EdgeInsets.only(bottom: 12),
    child: Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(title, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          ...children,
        ],
      ),
    ),
  );
}

class _Row extends StatelessWidget {
  const _Row(this.label, this.value);
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 4),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 110,
          child: Text(label, style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant)),
        ),
        Expanded(child: Text(value)),
      ],
    ),
  );
}
