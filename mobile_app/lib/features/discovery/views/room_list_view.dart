import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../core/config/app_config.dart';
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

  String _fullImageUrl(String path) =>
      path.startsWith('http') ? path : '${AppConfig.baseUrl}$path';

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
              ],
            ),
          ),
          const Divider(height: 1),
          Expanded(
            child: vm.isLoadingRooms
                ? const Center(child: CircularProgressIndicator())
                : vm.rooms.isEmpty
                    ? const Center(child: Text('Không có phòng trống phù hợp bộ lọc.'))
                    : ListView.builder(
                        padding: const EdgeInsets.all(12),
                        itemCount: vm.rooms.length,
                        itemBuilder: (context, index) {
                          final room = vm.rooms[index];
                          return Card(
                            margin: const EdgeInsets.only(bottom: 10),
                            child: ListTile(
                              leading: room.thumbnailPath != null
                                  ? ClipRRect(
                                      borderRadius: BorderRadius.circular(8),
                                      child: Image.network(
                                        _fullImageUrl(room.thumbnailPath!),
                                        width: 60,
                                        height: 60,
                                        fit: BoxFit.cover,
                                        errorBuilder: (_, __, ___) =>
                                            const Icon(Icons.meeting_room, size: 40),
                                      ),
                                    )
                                  : const Icon(Icons.meeting_room, size: 40),
                              title: Text(
                                'Phòng ${room.code} • Tầng ${room.floor}',
                                style: const TextStyle(fontWeight: FontWeight.bold),
                              ),
                              subtitle: Text(
                                '${room.rent.round()} đ/tháng • ${room.area} m² • Tối đa ${room.capacity} người',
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
        ],
      ),
    );
  }
}
