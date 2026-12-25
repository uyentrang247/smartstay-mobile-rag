import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../core/session/session_store.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../../../core/widgets/zoomable_image_viewer.dart';
import '../models/maintenance.dart';
import '../viewmodels/maintenance_detail_viewmodel.dart';
import '../widgets/maintenance_status_chip.dart';

class MaintenanceDetailView extends StatefulWidget {
  const MaintenanceDetailView({super.key});
  @override
  State<MaintenanceDetailView> createState() => _MaintenanceDetailViewState();
}

class _MaintenanceDetailViewState extends State<MaintenanceDetailView> {
  MaintenanceDetailViewModel get _model => context.read<MaintenanceDetailViewModel>();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _model.load();
    });
  }

  void _showResult(bool success, String message) {
    if (!mounted) return;
    final text = success ? message : _model.actionError;
    if (text != null) ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(text)));
  }

  Future<void> _cancel() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Hủy phiếu báo hỏng?'),
        content: const Text('Chủ trọ sẽ không xử lý phiếu này nữa.'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Giữ lại')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Hủy phiếu')),
        ],
      ),
    );
    if (confirmed == true && mounted) _showResult(await _model.cancel(), 'Đã hủy phiếu.');
  }

  Future<void> _complete() async {
    final note = await showDialog<String>(context: context, builder: (_) => const _ResolutionDialog());
    if (note != null && mounted) _showResult(await _model.complete(note), 'Đã hoàn tất phiếu.');
  }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<MaintenanceDetailViewModel>();
    final isLandlord = context.watch<SessionStore>().role == 'LANDLORD';
    final ticket = model.ticket;
    return Scaffold(
      appBar: AppBar(title: Text(ticket == null ? 'Phiếu báo hỏng' : 'Báo hỏng phòng ${ticket.roomCode}')),
      body: model.errorMessage != null
          ? ErrorRetryView(message: model.errorMessage!, onRetry: model.load)
          : ticket == null
          ? const LoadingView()
          : ListView(
              padding: const EdgeInsets.all(16),
              children: [
                _buildInfo(ticket, isLandlord),
                if (ticket.imageIds.isNotEmpty) ...[const SizedBox(height: 16), _buildImages(model, ticket)],
                const SizedBox(height: 24),
                if (isLandlord && ticket.isPending)
                  FilledButton(
                    onPressed: model.isSaving
                        ? null
                        : () async => _showResult(await model.accept(), 'Đã tiếp nhận phiếu.'),
                    child: const Text('Tiếp nhận'),
                  ),
                if (isLandlord && ticket.isInProgress)
                  FilledButton(onPressed: model.isSaving ? null : _complete, child: const Text('Hoàn tất')),
                if (!isLandlord && ticket.isPending)
                  OutlinedButton(
                    onPressed: model.isSaving ? null : _cancel,
                    style: OutlinedButton.styleFrom(foregroundColor: Theme.of(context).colorScheme.error),
                    child: const Text('Hủy phiếu'),
                  ),
              ],
            ),
    );
  }

  Widget _buildInfo(MaintenanceDetail ticket, bool isLandlord) {
    final small = Theme.of(context).textTheme.bodySmall;
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    maintenanceCategories[ticket.category] ?? ticket.category,
                    style: Theme.of(context).textTheme.titleMedium,
                  ),
                ),
                MaintenanceStatusChip(status: ticket.status),
              ],
            ),
            const SizedBox(height: 8),
            Text(ticket.description),
            const SizedBox(height: 12),
            Text('Gửi lúc ${formatDateTime(ticket.createdAt)}', style: small),
            if (ticket.updatedAt != null) Text('Cập nhật lúc ${formatDateTime(ticket.updatedAt!)}', style: small),
            if (isLandlord) Text('${ticket.tenantName} · ${ticket.tenantPhone}', style: small),
            if (ticket.resolutionNote != null) ...[
              const Divider(height: 24),
              Text('Ghi chú xử lý', style: Theme.of(context).textTheme.titleSmall),
              const SizedBox(height: 4),
              Text(ticket.resolutionNote!),
            ],
          ],
        ),
      ),
    );
  }

  Widget _buildImages(MaintenanceDetailViewModel model, MaintenanceDetail ticket) => Wrap(
    spacing: 12,
    runSpacing: 12,
    children: [
      for (final (index, imageId) in ticket.imageIds.indexed)
        SizedBox(
          width: 100,
          height: 100,
          child: FutureBuilder<Uint8List>(
            future: model.image(imageId),
            builder: (context, snapshot) {
              if (snapshot.hasError) return const Center(child: Icon(Icons.broken_image_outlined));
              final bytes = snapshot.data;
              if (bytes == null) return const Center(child: CircularProgressIndicator());
              return Semantics(
                button: true,
                label: 'Phóng to ảnh ${index + 1}',
                child: InkWell(
                  onTap: () => ZoomableImageViewer.show(
                    context,
                    imageProvider: MemoryImage(bytes),
                    title: 'Ảnh ${index + 1}/${ticket.imageIds.length}',
                  ),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(10),
                    child: Image.memory(
                      bytes,
                      fit: BoxFit.cover,
                      errorBuilder: (_, _, _) => const Center(child: Icon(Icons.broken_image_outlined)),
                    ),
                  ),
                ),
              );
            },
          ),
        ),
    ],
  );
}

class _ResolutionDialog extends StatefulWidget {
  const _ResolutionDialog();
  @override
  State<_ResolutionDialog> createState() => _ResolutionDialogState();
}

class _ResolutionDialogState extends State<_ResolutionDialog> {
  final _form = GlobalKey<FormState>();
  final _note = TextEditingController();

  @override
  void dispose() {
    _note.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Hoàn tất phiếu'),
    content: Form(
      key: _form,
      child: TextFormField(
        controller: _note,
        autofocus: true,
        minLines: 2,
        maxLines: 4,
        maxLength: 1000,
        decoration: const InputDecoration(labelText: 'Ghi chú xử lý'),
        validator: validateResolution,
      ),
    ),
    actions: [
      TextButton(onPressed: () => Navigator.pop(context), child: const Text('Đóng')),
      FilledButton(
        onPressed: () {
          if (_form.currentState!.validate()) Navigator.pop(context, _note.text);
        },
        child: const Text('Hoàn tất'),
      ),
    ],
  );
}
