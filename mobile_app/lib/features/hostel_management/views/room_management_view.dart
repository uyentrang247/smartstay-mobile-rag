import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../../../core/widgets/room_image_widget.dart';
import '../../discovery/models/discovery_models.dart';
import '../../discovery/views/room_detail_view.dart';
import '../viewmodels/hostel_management_viewmodel.dart';
import 'hostel_edit_view.dart';
import 'room_form_view.dart';

class RoomManagementView extends StatefulWidget {
  const RoomManagementView({super.key});

  @override
  State<RoomManagementView> createState() => _RoomManagementViewState();
}

class _RoomManagementViewState extends State<RoomManagementView> {
  final TextEditingController _searchCtrl = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final vm = context.read<HostelManagementViewModel>();
      _searchCtrl.text = vm.searchQuery;
      vm.loadAll();
    });
  }

  @override
  void dispose() {
    _searchCtrl.dispose();
    super.dispose();
  }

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
      SnackBar(
        content: Text(ok ? 'Đã xóa phòng ${room.code}.' : (vm.errorMessage ?? 'Xóa thất bại.')),
      ),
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
    final groupedRooms = vm.filteredRoomsByFloor;

    return Scaffold(
      body: RefreshIndicator(
        onRefresh: vm.loadAll,
        child: vm.isLoading
            ? const LoadingView(message: 'Đang tải danh sách phòng...')
            : (vm.errorMessage != null && vm.hostel == null && vm.rooms.isEmpty)
                ? ErrorRetryView(
                    message: vm.errorMessage!,
                    onRetry: vm.loadAll,
                  )
                : ListView(
                padding: const EdgeInsets.fromLTRB(12, 12, 12, 88),
                children: [
                  // Thẻ thông tin khu trọ + đơn giá + nút sửa GPS 1 chạm
                  if (vm.hostel != null)
                    Card(
                      child: ListTile(
                        leading: const Icon(Icons.home_work_outlined, color: Colors.teal),
                        title: Text(
                          vm.hostel!.name,
                          style: const TextStyle(fontWeight: FontWeight.bold),
                        ),
                        subtitle: Text(
                          '${vm.hostel!.address}\n'
                          'Điện ${formatVnd(vm.hostel!.electricityPrice)}/kWh • '
                          'Nước ${formatVnd(vm.hostel!.waterPrice)}/m³ • '
                          'DV ${vm.hostel!.serviceFee > 0 ? '${formatVnd(vm.hostel!.serviceFee)}/tháng' : 'Miễn phí'}\n'
                          'GPS: ${vm.hostel!.latitude.toStringAsFixed(5)}, ${vm.hostel!.longitude.toStringAsFixed(5)}',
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

                  // Thanh tìm kiếm nhanh theo mã phòng / tiện ích / tầng
                  TextField(
                    controller: _searchCtrl,
                    onChanged: vm.setSearchQuery,
                    decoration: InputDecoration(
                      hintText: 'Tìm theo mã phòng, tiện ích (VD: 101, máy lạnh)...',
                      prefixIcon: const Icon(Icons.search),
                      suffixIcon: vm.searchQuery.isNotEmpty
                          ? IconButton(
                              tooltip: 'Xóa từ khóa',
                              icon: const Icon(Icons.clear),
                              onPressed: () {
                                _searchCtrl.clear();
                                vm.setSearchQuery('');
                              },
                            )
                          : null,
                      isDense: true,
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                  ),
                  const SizedBox(height: 10),

                  // Lọc nhanh theo trạng thái kèm bộ đếm
                  SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    child: Row(
                      children: [
                        ChoiceChip(
                          label: Text('Tất cả (${vm.rooms.length})'),
                          selected: vm.statusFilter == null,
                          onSelected: (_) => vm.setStatusFilter(null),
                        ),
                        const SizedBox(width: 8),
                        ChoiceChip(
                          avatar: const Icon(
                            Icons.check_circle_outline,
                            size: 16,
                            color: Colors.green,
                          ),
                          label: Text('Trống (${vm.availableCount})'),
                          selected: vm.statusFilter == 'AVAILABLE',
                          onSelected: (_) => vm.setStatusFilter(
                            vm.statusFilter == 'AVAILABLE' ? null : 'AVAILABLE',
                          ),
                        ),
                        const SizedBox(width: 8),
                        ChoiceChip(
                          avatar: const Icon(Icons.person_outline, size: 16, color: Colors.blue),
                          label: Text('Đang thuê (${vm.occupiedCount})'),
                          selected: vm.statusFilter == 'OCCUPIED',
                          onSelected: (_) => vm.setStatusFilter(
                            vm.statusFilter == 'OCCUPIED' ? null : 'OCCUPIED',
                          ),
                        ),
                        const SizedBox(width: 8),
                        ChoiceChip(
                          avatar: const Icon(Icons.build_outlined, size: 16, color: Colors.orange),
                          label: Text('Bảo trì (${vm.maintenanceCount})'),
                          selected: vm.statusFilter == 'MAINTENANCE',
                          onSelected: (_) => vm.setStatusFilter(
                            vm.statusFilter == 'MAINTENANCE' ? null : 'MAINTENANCE',
                          ),
                        ),
                      ],
                    ),
                  ),

                  // Lọc nhanh theo tầng (chỉ hiện khi có từ 2 tầng trở lên)
                  if (vm.availableFloors.length > 1) ...[
                    const SizedBox(height: 8),
                    SingleChildScrollView(
                      scrollDirection: Axis.horizontal,
                      child: Row(
                        children: [
                          FilterChip(
                            label: const Text('Mọi tầng'),
                            selected: vm.floorFilter == null,
                            onSelected: (_) => vm.setFloorFilter(null),
                          ),
                          const SizedBox(width: 8),
                          ...vm.availableFloors.map(
                            (floor) => Padding(
                              padding: const EdgeInsets.only(right: 8),
                              child: FilterChip(
                                label: Text('Tầng $floor'),
                                selected: vm.floorFilter == floor,
                                onSelected: (_) => vm.setFloorFilter(
                                  vm.floorFilter == floor ? null : floor,
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],

                  const SizedBox(height: 10),

                  if (vm.errorMessage != null)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: Text(vm.errorMessage!, style: const TextStyle(color: Colors.red)),
                    ),

                  if (vm.rooms.isEmpty)
                    const Padding(
                      padding: EdgeInsets.only(top: 24),
                      child: EmptyStateView(
                        icon: Icons.meeting_room_outlined,
                        title: 'Chưa có phòng nào',
                        message: 'Nhấn nút "Thêm phòng" ở góc dưới để tạo phòng đầu tiên.',
                      ),
                    )
                  else if (groupedRooms.isEmpty)
                    Padding(
                      padding: const EdgeInsets.only(top: 24),
                      child: EmptyStateView(
                        icon: Icons.filter_alt_off_outlined,
                        title: 'Không có phòng phù hợp',
                        message: 'Không có phòng nào khớp bộ lọc hiện tại.',
                        action: OutlinedButton.icon(
                          onPressed: () {
                            _searchCtrl.clear();
                            vm.clearFilters();
                          },
                          icon: const Icon(Icons.filter_alt_off_outlined),
                          label: const Text('Xóa bộ lọc'),
                        ),
                      ),
                    )
                  else
                    // Danh sách phòng nhóm theo tầng
                    ...groupedRooms.entries.map(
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
                                onTap: () {
                                  Navigator.of(context).push(
                                    MaterialPageRoute(
                                      builder: (_) => RoomDetailView(roomId: room.id),
                                    ),
                                  );
                                },
                                leading: RoomImageWidget(
                                  imageUrl: room.thumbnailPath,
                                  width: 56,
                                  height: 56,
                                  borderRadius: BorderRadius.circular(8),
                                  memCacheWidth: 200,
                                  fallbackIcon: Icons.meeting_room_outlined,
                                  fallbackIconSize: 28,
                                ),
                                title: Row(
                                  children: [
                                    Flexible(
                                      child: Text(
                                        'Phòng ${room.code}',
                                        style: const TextStyle(fontWeight: FontWeight.bold),
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    _StatusBadge(status: room.status),
                                  ],
                                ),
                                subtitle: Text(
                                  '${formatVnd(room.rent)}/tháng • ${room.area} m² • ${room.images.length} ảnh'
                                  '${room.status == 'OCCUPIED' ? '\nĐang có hợp đồng (chỉ về Trống khi kết thúc HĐ)' : ''}',
                                ),
                                isThreeLine: room.status == 'OCCUPIED',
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
                                    const PopupMenuItem(
                                      value: 'edit',
                                      child: Text('Sửa phòng & ảnh'),
                                    ),
                                    if (room.status != 'OCCUPIED')
                                      PopupMenuItem(
                                        value: 'toggle',
                                        child: Text(
                                          room.status == 'AVAILABLE'
                                              ? 'Chuyển sang Bảo trì'
                                              : 'Chuyển sang Trống',
                                        ),
                                      ),
                                    if (room.status != 'OCCUPIED')
                                      const PopupMenuItem(
                                        value: 'delete',
                                        child: Text('Xóa phòng'),
                                      ),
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
