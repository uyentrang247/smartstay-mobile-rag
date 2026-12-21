import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../core/config/app_config.dart';
import '../../discovery/models/discovery_models.dart';
import '../viewmodels/hostel_management_viewmodel.dart';
import 'hostel_edit_view.dart';
import 'room_form_view.dart';

class RoomManagementView extends StatefulWidget {
  const RoomManagementView({super.key});

  @override
  State<RoomManagementView> createState() => _RoomManagementViewState();
}

class _RoomManagementViewState extends State<RoomManagementView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<HostelManagementViewModel>().loadAll();
    });
  }

  String _fullImageUrl(String path) =>
      path.startsWith('http') ? path : '${AppConfig.baseUrl}$path';

  Future<void> _confirmDelete(RoomSummaryModel room) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Xóa phòng ${room.code}?'),
        content: const Text(
          'Chỉ xóa được phòng chưa từng có hợp đồng. Bạn có chắc muốn xóa?',
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Hủy')),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Xóa')),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    final vm = context.read<HostelManagementViewModel>();
    final ok = await vm.deleteRoom(room.id);
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text(ok ? 'Đã xóa phòng ${room.code}.' : (vm.errorMessage ?? 'Xóa thất bại.'))),
    );
  }

  Future<void> _toggleStatus(RoomSummaryModel room) async {
    final vm = context.read<HostelManagementViewModel>();
    final ok = await vm.toggleAvailableMaintenance(room);
    if (!mounted) return;
    if (!ok) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.errorMessage ?? 'Không đổi được trạng thái.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<HostelManagementViewModel>();

    return Scaffold(
      body: RefreshIndicator(
        onRefresh: vm.loadAll,
        child: vm.isLoading
            ? const Center(child: CircularProgressIndicator())
            : ListView(
                padding: const EdgeInsets.fromLTRB(12, 12, 12, 88),
                children: [
                  // Thẻ thông tin khu trọ + nút sửa GPS 1 chạm
                  if (vm.hostel != null)
                    Card(
                      child: ListTile(
                        leading: const Icon(Icons.home_work_outlined, color: Colors.teal),
                        title: Text(
                          vm.hostel!.name,
                          style: const TextStyle(fontWeight: FontWeight.bold),
                        ),
                        subtitle: Text(
                          '${vm.hostel!.address}\nGPS: ${vm.hostel!.latitude.toStringAsFixed(5)}, ${vm.hostel!.longitude.toStringAsFixed(5)}',
                        ),
                        isThreeLine: true,
                        trailing: IconButton(
                          icon: const Icon(Icons.edit_location_alt_outlined),
                          tooltip: 'Sửa khu trọ & GPS',
                          onPressed: () {
                            Navigator.of(context).push(
                              MaterialPageRoute(builder: (_) => const HostelEditView()),
                            );
                          },
                        ),
                      ),
                    ),
                  const SizedBox(height: 8),

                  // Chip đếm số lượng phòng theo trạng thái
                  Wrap(
                    spacing: 8,
                    runSpacing: 6,
                    children: [
                      Chip(
                        avatar: const Icon(Icons.check_circle_outline, size: 18, color: Colors.green),
                        label: Text('Trống: ${vm.availableCount}'),
                      ),
                      Chip(
                        avatar: const Icon(Icons.person_outline, size: 18, color: Colors.blue),
                        label: Text('Đang thuê: ${vm.occupiedCount}'),
                      ),
                      Chip(
                        avatar: const Icon(Icons.build_outlined, size: 18, color: Colors.orange),
                        label: Text('Bảo trì: ${vm.maintenanceCount}'),
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),

                  if (vm.errorMessage != null)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: Text(vm.errorMessage!, style: const TextStyle(color: Colors.red)),
                    ),

                  if (vm.rooms.isEmpty)
                    const Padding(
                      padding: EdgeInsets.only(top: 40),
                      child: Center(child: Text('Chưa có phòng nào. Nhấn nút + để thêm phòng.')),
                    )
                  else
                    // Danh sách phòng nhóm theo tầng
                    ...vm.roomsByFloor.entries.map(
                      (entry) => Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Padding(
                            padding: const EdgeInsets.symmetric(vertical: 8),
                            child: Text(
                              'Tầng ${entry.key} (${entry.value.length} phòng)',
                              style: const TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
                            ),
                          ),
                          ...entry.value.map(
                            (room) => Card(
                              margin: const EdgeInsets.only(bottom: 8),
                              child: ListTile(
                                leading: room.thumbnailPath != null
                                    ? ClipRRect(
                                        borderRadius: BorderRadius.circular(8),
                                        child: Image.network(
                                          _fullImageUrl(room.thumbnailPath!),
                                          width: 56,
                                          height: 56,
                                          fit: BoxFit.cover,
                                          errorBuilder: (_, __, ___) =>
                                              const Icon(Icons.meeting_room, size: 36),
                                        ),
                                      )
                                    : const Icon(Icons.meeting_room, size: 36),
                                title: Row(
                                  children: [
                                    Text(
                                      'Phòng ${room.code}',
                                      style: const TextStyle(fontWeight: FontWeight.bold),
                                    ),
                                    const SizedBox(width: 8),
                                    _StatusBadge(status: room.status),
                                  ],
                                ),
                                subtitle: Text(
                                  '${room.rent.round()} đ/tháng • ${room.area} m² • ${room.images.length} ảnh',
                                ),
                                trailing: PopupMenuButton<String>(
                                  onSelected: (action) {
                                    if (action == 'edit') {
                                      Navigator.of(context).push(
                                        MaterialPageRoute(
                                          builder: (_) => RoomFormView(editingRoom: room),
                                        ),
                                      );
                                    } else if (action == 'toggle') {
                                      _toggleStatus(room);
                                    } else if (action == 'delete') {
                                      _confirmDelete(room);
                                    }
                                  },
                                  itemBuilder: (_) => [
                                    const PopupMenuItem(value: 'edit', child: Text('Sửa phòng & ảnh')),
                                    if (room.status != 'OCCUPIED')
                                      PopupMenuItem(
                                        value: 'toggle',
                                        child: Text(
                                          room.status == 'AVAILABLE'
                                              ? 'Chuyển sang Bảo trì'
                                              : 'Chuyển sang Trống',
                                        ),
                                      ),
                                    const PopupMenuItem(value: 'delete', child: Text('Xóa phòng')),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                ],
              ),
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () {
          Navigator.of(context).push(
            MaterialPageRoute(builder: (_) => const RoomFormView()),
          );
        },
        icon: const Icon(Icons.add),
        label: const Text('Thêm phòng'),
      ),
    );
  }
}

class _StatusBadge extends StatelessWidget {
  const _StatusBadge({required this.status});
  final String status;

  @override
  Widget build(BuildContext context) {
    final (label, color) = switch (status) {
      'OCCUPIED' => ('Đang thuê', Colors.blue),
      'MAINTENANCE' => ('Bảo trì', Colors.orange),
      _ => ('Trống', Colors.green),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.14),
        borderRadius: BorderRadius.circular(10),
      ),
      child: Text(label, style: TextStyle(fontSize: 11, color: color, fontWeight: FontWeight.w600)),
    );
  }
}
