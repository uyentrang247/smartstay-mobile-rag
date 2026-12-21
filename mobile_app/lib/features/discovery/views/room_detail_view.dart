import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/config/app_config.dart';
import '../viewmodels/discovery_viewmodel.dart';

class RoomDetailView extends StatefulWidget {
  const RoomDetailView({super.key, required this.roomId});

  final int roomId;

  @override
  State<RoomDetailView> createState() => _RoomDetailViewState();
}

class _RoomDetailViewState extends State<RoomDetailView> {
  int _currentPage = 0;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<DiscoveryViewModel>().loadRoomDetail(widget.roomId);
    });
  }

  String _fullImageUrl(String path) =>
      path.startsWith('http') ? path : '${AppConfig.baseUrl}$path';

  void _openZoomViewer(BuildContext context, List<String> urls, int initialIndex) {
    Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => _FullScreenZoomGallery(urls: urls, initialIndex: initialIndex),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<DiscoveryViewModel>();
    final room = vm.roomDetail;

    return Scaffold(
      appBar: AppBar(title: Text(room != null ? 'Phòng ${room.code}' : 'Chi tiết phòng')),
      body: vm.isLoadingDetail
          ? const Center(child: CircularProgressIndicator())
          : room == null
              ? Center(child: Text(vm.errorMessage ?? 'Không tìm thấy thông tin phòng.'))
              : ListView(
                  children: [
                    // Bộ ảnh vuốt ngang + bấm phóng to
                    SizedBox(
                      height: 240,
                      child: room.images.isEmpty
                          ? Container(
                              color: Colors.grey.shade200,
                              child: const Center(
                                child: Icon(Icons.photo_library_outlined, size: 56),
                              ),
                            )
                          : Stack(
                              children: [
                                PageView.builder(
                                  itemCount: room.images.length,
                                  onPageChanged: (i) => setState(() => _currentPage = i),
                                  itemBuilder: (context, index) {
                                    final urls =
                                        room.images.map((e) => _fullImageUrl(e.path)).toList();
                                    return GestureDetector(
                                      onTap: () => _openZoomViewer(context, urls, index),
                                      child: Image.network(
                                        urls[index],
                                        fit: BoxFit.cover,
                                        width: double.infinity,
                                        errorBuilder: (_, __, ___) => const Center(
                                          child: Icon(Icons.broken_image, size: 48),
                                        ),
                                      ),
                                    );
                                  },
                                ),
                                Positioned(
                                  right: 12,
                                  bottom: 12,
                                  child: Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 10,
                                      vertical: 4,
                                    ),
                                    decoration: BoxDecoration(
                                      color: Colors.black54,
                                      borderRadius: BorderRadius.circular(12),
                                    ),
                                    child: Text(
                                      '${_currentPage + 1}/${room.images.length} (chạm để phóng to)',
                                      style: const TextStyle(color: Colors.white, fontSize: 12),
                                    ),
                                  ),
                                ),
                              ],
                            ),
                    ),

                    Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Phòng ${room.code} - ${room.hostelName}',
                            style: const TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
                          ),
                          const SizedBox(height: 6),
                          Text(
                            '${room.rent.round()} đ/tháng',
                            style: const TextStyle(
                              fontSize: 18,
                              color: Colors.teal,
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                          const SizedBox(height: 12),
                          _InfoRow(label: 'Địa chỉ', value: room.hostelAddress),
                          _InfoRow(label: 'Tầng', value: 'Tầng ${room.floor}'),
                          _InfoRow(label: 'Diện tích', value: '${room.area} m²'),
                          _InfoRow(label: 'Tiền cọc', value: '${room.deposit.round()} đ'),
                          _InfoRow(label: 'Sức chứa', value: 'Tối đa ${room.capacity} người'),
                          _InfoRow(
                            label: 'Tiện ích',
                            value: room.amenities.isEmpty ? 'Cơ bản' : room.amenities,
                          ),
                          const SizedBox(height: 20),
                          Row(
                            children: [
                              Expanded(
                                child: OutlinedButton.icon(
                                  onPressed: () => launchUrl(
                                    Uri.parse(
                                      'https://www.google.com/maps/dir/?api=1&destination=${room.latitude},${room.longitude}',
                                    ),
                                    mode: LaunchMode.externalApplication,
                                  ),
                                  icon: const Icon(Icons.directions),
                                  label: const Text('Chỉ đường'),
                                ),
                              ),
                              const SizedBox(width: 12),
                              Expanded(
                                child: FilledButton.icon(
                                  onPressed: () => launchUrl(Uri.parse('tel:${room.hostelPhone}')),
                                  icon: const Icon(Icons.phone),
                                  label: const Text('Gọi chủ trọ'),
                                ),
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
    );
  }
}

class _InfoRow extends StatelessWidget {
  const _InfoRow({required this.label, required this.value});
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 100,
            child: Text(label, style: TextStyle(color: Colors.grey.shade700)),
          ),
          Expanded(
            child: Text(value, style: const TextStyle(fontWeight: FontWeight.w500)),
          ),
        ],
      ),
    );
  }
}

class _FullScreenZoomGallery extends StatelessWidget {
  const _FullScreenZoomGallery({required this.urls, required this.initialIndex});

  final List<String> urls;
  final int initialIndex;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: const Text('Xem ảnh phòng'),
      ),
      body: PageView.builder(
        controller: PageController(initialPage: initialIndex),
        itemCount: urls.length,
        itemBuilder: (_, index) => Center(
          child: InteractiveViewer(
            minScale: 1,
            maxScale: 4,
            child: Image.network(urls[index], fit: BoxFit.contain),
          ),
        ),
      ),
    );
  }
}
