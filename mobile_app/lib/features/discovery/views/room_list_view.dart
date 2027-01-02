import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../../../core/widgets/room_image_widget.dart';
import '../viewmodels/discovery_viewmodel.dart';
import 'room_detail_view.dart';

class RoomListView extends StatefulWidget {
  const RoomListView({
    super.key,
    required this.hostelId,
    required this.hostelName,
  });

  final int hostelId;
  final String hostelName;

  @override
  State<RoomListView> createState() => _RoomListViewState();
}

class _RoomListViewState extends State<RoomListView> {
  double? _maxRent;
  int? _floor;
  int? _minCapacity;

  bool get _hasActiveFilter => _maxRent != null || _floor != null || _minCapacity != null;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _applyFilter());
  }

  Future<void> _applyFilter() async {
    await context.read<DiscoveryViewModel>().loadRooms(
          hostelId: widget.hostelId,
          maxRent: _maxRent,
          floor: _floor,
          minCapacity: _minCapacity,
        );
  }

  void _resetFilters() {
    setState(() {
      _maxRent = null;
      _floor = null;
      _minCapacity = null;
    });
    _applyFilter();
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<DiscoveryViewModel>();

    return Scaffold(
      appBar: AppBar(title: Text('Phòng trống - ${widget.hostelName}')),
      body: Column(
        children: [
          // Bộ lọc giá / tầng / sức chứa
          SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
            child: Row(
              children: [
                DropdownButton<double?>(
                  value: _maxRent,
                  hint: const Text('Mức giá'),
                  items: const [
                    DropdownMenuItem(value: null, child: Text('Mọi giá')),
                    DropdownMenuItem(value: 2000000, child: Text('≤ 2 triệu')),
                    DropdownMenuItem(value: 3000000, child: Text('≤ 3 triệu')),
                    DropdownMenuItem(value: 5000000, child: Text('≤ 5 triệu')),
                  ],
                  onChanged: (v) {
                    setState(() => _maxRent = v);
                    _applyFilter();
                  },
                ),
                const SizedBox(width: 12),
                DropdownButton<int?>(
                  value: _floor,
                  hint: const Text('Tầng'),
                  items: const [
                    DropdownMenuItem(value: null, child: Text('Mọi tầng')),
                    DropdownMenuItem(value: 1, child: Text('Tầng 1')),
                    DropdownMenuItem(value: 2, child: Text('Tầng 2')),
                    DropdownMenuItem(value: 3, child: Text('Tầng 3')),
                    DropdownMenuItem(value: 4, child: Text('Tầng 4')),
                  ],
                  onChanged: (v) {
                    setState(() => _floor = v);
                    _applyFilter();
                  },
                ),
                const SizedBox(width: 12),
                DropdownButton<int?>(
                  value: _minCapacity,
                  hint: const Text('Sức chứa'),
                  items: const [
                    DropdownMenuItem(value: null, child: Text('Mọi sức chứa')),
                    DropdownMenuItem(value: 1, child: Text('≥ 1 người')),
                    DropdownMenuItem(value: 2, child: Text('≥ 2 người')),
                    DropdownMenuItem(value: 3, child: Text('≥ 3 người')),
                  ],
                  onChanged: (v) {
                    setState(() => _minCapacity = v);
                    _applyFilter();
                  },
                ),
                if (_hasActiveFilter) ...[
                  const SizedBox(width: 8),
                  TextButton.icon(
                    onPressed: _resetFilters,
                    icon: const Icon(Icons.clear, size: 16),
                    label: const Text('Xóa lọc'),
                  ),
                ],
              ],
            ),
          ),
          const Divider(height: 1),
          Expanded(
            child: vm.isLoadingRooms
                ? const LoadingView(message: 'Đang tải danh sách phòng...')
                : vm.errorMessage != null
                    ? ErrorRetryView(
                        message: vm.errorMessage!,
                        onRetry: _applyFilter,
                      )
                    : vm.rooms.isEmpty
                        ? EmptyStateView(
                            icon: Icons.meeting_room_outlined,
                            title: 'Chưa có phòng trống',
                            message: 'Không có phòng trống phù hợp bộ lọc.',
                            action: _hasActiveFilter
                                ? OutlinedButton(
                                    onPressed: _resetFilters,
                                    child: const Text('Xem tất cả phòng trống'),
                                  )
                                : null,
                          )
                        : RefreshIndicator(
                        onRefresh: _applyFilter,
                        child: ListView.builder(
                          padding: const EdgeInsets.all(12),
                          itemCount: vm.rooms.length,
                          itemBuilder: (context, index) {
                            final room = vm.rooms[index];
                            return Card(
                              margin: const EdgeInsets.only(bottom: 10),
                              child: ListTile(
                                contentPadding: const EdgeInsets.symmetric(
                                  horizontal: 12,
                                  vertical: 6,
                                ),
                                leading: RoomImageWidget(
                                  imageUrl: room.thumbnailPath,
                                  width: 64,
                                  height: 64,
                                  borderRadius: BorderRadius.circular(8),
                                  memCacheWidth: 200,
                                  fallbackIcon: Icons.meeting_room_outlined,
                                  fallbackIconSize: 28,
                                ),
                                title: Text(
                                  'Phòng ${room.code} • Tầng ${room.floor}',
                                  style: const TextStyle(fontWeight: FontWeight.bold),
                                ),
                                subtitle: Text(
                                  '${formatVnd(room.rent)}/tháng • ${room.area} m² • Tối đa ${room.capacity} người',
                                ),
                                trailing: const Icon(Icons.chevron_right),
                                onTap: () {
                                  Navigator.of(context).push(
                                    MaterialPageRoute(
                                      builder: (_) => RoomDetailView(roomId: room.id),
                                    ),
                                  );
                                },
                              ),
                            );
                          },
                        ),
                      ),
          ),
        ],
      ),
    );
  }
}
