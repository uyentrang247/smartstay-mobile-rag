import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../../../core/widgets/loading_view.dart';
import '../../../core/widgets/room_image_widget.dart';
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

  void _openZoomViewer(BuildContext context, List<String> paths, int initialIndex) {
    Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => _FullScreenZoomGallery(paths: paths, initialIndex: initialIndex),
      ),
    );
  }

  (String, Color) _statusBadgeInfo(String status) => switch (status) {
        'OCCUPIED' => ('Đang thuê', Colors.blue),
        'MAINTENANCE' => ('Bảo trì', Colors.orange),
        _ => ('Phòng trống', Colors.green),
      };

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<DiscoveryViewModel>();
    final room = vm.roomDetail;

    return Scaffold(
      appBar: AppBar(title: Text(room != null ? 'Phòng ${room.code}' : 'Chi tiết phòng')),
      body: vm.isLoadingDetail
          ? const LoadingView(message: 'Đang tải thông tin phòng...')
          : room == null
              ? ErrorRetryView(
                  message: vm.errorMessage ?? 'Không tìm thấy thông tin phòng.',
                  onRetry: () =>
                      context.read<DiscoveryViewModel>().loadRoomDetail(widget.roomId),
                )
              : ListView(
                  children: [
                    // Bộ ảnh vuốt ngang + cache mượt + bấm phóng to
                    SizedBox(
                      height: 250,
                      child: room.images.isEmpty
                          ? const RoomImageWidget(
                              imageUrl: null,
                              width: double.infinity,
                              height: 250,
                              fallbackIcon: Icons.photo_library_outlined,
                              fallbackIconSize: 56,
                            )
                          : Stack(
                              children: [
                                PageView.builder(
                                  itemCount: room.images.length,
                                  onPageChanged: (i) => setState(() => _currentPage = i),
                                  itemBuilder: (context, index) {
                                    final paths = room.images.map((e) => e.path).toList();
                                    return GestureDetector(
                                      onTap: () => _openZoomViewer(context, paths, index),
                                      child: RoomImageWidget(
                                        imageUrl: paths[index],
                                        width: double.infinity,
                                        height: 250,
                                        memCacheWidth: 1080,
                                        fallbackIcon: Icons.broken_image_outlined,
                                        fallbackIconSize: 48,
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
                                      '${_currentPage + 1}/${room.images.length} • Chạm để phóng to',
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
                          Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Expanded(
                                child: Text(
                                  'Phòng ${room.code} - ${room.hostelName}',
                                  style: const TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
                                ),
                              ),
                              const SizedBox(width: 8),
                              Builder(
                                builder: (_) {
                                  final (label, color) = _statusBadgeInfo(room.status);
                                  return Container(
                                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                                    decoration: BoxDecoration(
                                      color: color.withValues(alpha: 0.14),
                                      borderRadius: BorderRadius.circular(12),
                                    ),
                                    child: Text(
                                      label,
                                      style: TextStyle(
                                        color: color,
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                      ),
                                    ),
                                  );
                                },
                              ),
                            ],
                          ),
                          const SizedBox(height: 6),
                          Text(
                            '${formatVnd(room.rent)}/tháng',
                            style: const TextStyle(
                              fontSize: 19,
                              color: Colors.teal,
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                          const SizedBox(height: 14),

                          // Thông tin cơ bản phòng
                          _InfoRow(label: 'Địa chỉ', value: room.hostelAddress),
                          _InfoRow(label: 'Tầng', value: 'Tầng ${room.floor}'),
                          _InfoRow(label: 'Diện tích', value: '${room.area} m²'),
                          _InfoRow(label: 'Tiền cọc', value: formatVnd(room.deposit)),
                          _InfoRow(label: 'Sức chứa', value: 'Tối đa ${room.capacity} người'),
                          const SizedBox(height: 14),

                          // Bảng đơn giá điện / nước / phí dịch vụ của khu trọ
                          Card(
                            elevation: 0,
                            color: Colors.teal.withValues(alpha: 0.06),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(12),
                              side: BorderSide(color: Colors.teal.withValues(alpha: 0.25)),
                            ),
                            child: Padding(
                              padding: const EdgeInsets.all(14),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Row(
                                    children: [
                                      Icon(Icons.receipt_long_outlined, size: 18, color: Colors.teal),
                                      SizedBox(width: 6),
                                      Expanded(
                                        child: Text(
                                          'Đơn giá điện, nước & phí dịch vụ',
                                          style: TextStyle(
                                            fontWeight: FontWeight.bold,
                                            fontSize: 15,
                                            color: Colors.teal,
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 10),
                                  Row(
                                    children: [
                                      Expanded(
                                        child: _UtilityPriceTile(
                                          icon: Icons.bolt_outlined,
                                          iconColor: Colors.amber.shade800,
                                          label: 'Tiền điện',
                                          value: room.electricityPrice > 0
                                              ? '${formatVnd(room.electricityPrice)}/kWh'
                                              : 'Theo thỏa thuận',
                                        ),
                                      ),
                                      const SizedBox(width: 8),
                                      Expanded(
                                        child: _UtilityPriceTile(
                                          icon: Icons.water_drop_outlined,
                                          iconColor: Colors.blue.shade700,
                                          label: 'Tiền nước',
                                          value: room.waterPrice > 0
                                              ? '${formatVnd(room.waterPrice)}/m³'
                                              : 'Theo thỏa thuận',
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 8),
                                  _UtilityPriceTile(
                                    icon: Icons.miscellaneous_services_outlined,
                                    iconColor: Colors.deepPurple.shade600,
                                    label: 'Phí dịch vụ (rác, vệ sinh, wifi...)',
                                    value: room.serviceFee > 0
                                        ? '${formatVnd(room.serviceFee)}/tháng'
                                        : 'Miễn phí',
                                  ),
                                ],
                              ),
                            ),
                          ),
                          const SizedBox(height: 14),

                          // Tiện ích dạng chip dễ đọc
                          const Text(
                            'Tiện ích phòng',
                            style: TextStyle(fontWeight: FontWeight.bold, fontSize: 15),
                          ),
                          const SizedBox(height: 8),
                          Builder(
                            builder: (_) {
                              final tags = room.amenities
                                  .split(',')
                                  .map((e) => e.trim())
                                  .where((e) => e.isNotEmpty)
                                  .toList();
                              if (tags.isEmpty) {
                                return Text(
                                  'Tiện ích cơ bản',
                                  style: TextStyle(color: Colors.grey.shade700),
                                );
                              }
                              return Wrap(
                                spacing: 8,
                                runSpacing: 6,
                                children: tags
                                    .map(
                                      (tag) => Chip(
                                        label: Text(tag),
                                        visualDensity: VisualDensity.compact,
                                      ),
                                    )
                                    .toList(),
                              );
                            },
                          ),
                          const SizedBox(height: 22),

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
                                  label: const Text(
                                    'Chỉ đường',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                              ),
                              const SizedBox(width: 12),
                              Expanded(
                                child: FilledButton.icon(
                                  onPressed: room.hostelPhone.trim().isEmpty
                                      ? null
                                      : () => launchUrl(Uri.parse('tel:${room.hostelPhone.trim()}')),
                                  icon: const Icon(Icons.phone),
                                  label: const Text(
                                    'Gọi chủ trọ',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                  ),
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

class _UtilityPriceTile extends StatelessWidget {
  const _UtilityPriceTile({
    required this.icon,
    required this.iconColor,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final Color iconColor;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: Colors.grey.shade200),
      ),
      child: Row(
        children: [
          Icon(icon, size: 20, color: iconColor),
          const SizedBox(width: 8),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(label, style: TextStyle(fontSize: 11, color: Colors.grey.shade700)),
                const SizedBox(height: 2),
                Text(value, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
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

class _FullScreenZoomGallery extends StatefulWidget {
  const _FullScreenZoomGallery({required this.paths, required this.initialIndex});

  final List<String> paths;
  final int initialIndex;

  @override
  State<_FullScreenZoomGallery> createState() => _FullScreenZoomGalleryState();
}

class _FullScreenZoomGalleryState extends State<_FullScreenZoomGallery> {
  late final PageController _pageController;
  late int _index;

  @override
  void initState() {
    super.initState();
    _index = widget.initialIndex;
    _pageController = PageController(initialPage: widget.initialIndex);
  }

  @override
  void dispose() {
    _pageController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text('Ảnh phòng (${_index + 1}/${widget.paths.length})'),
      ),
      body: PageView.builder(
        controller: _pageController,
        itemCount: widget.paths.length,
        onPageChanged: (i) => setState(() => _index = i),
        itemBuilder: (_, index) => Center(
          child: InteractiveViewer(
            minScale: 1,
            maxScale: 4,
            child: RoomImageWidget(
              imageUrl: widget.paths[index],
              fit: BoxFit.contain,
              memCacheWidth: null,
              fallbackIcon: Icons.broken_image_outlined,
              fallbackIconSize: 56,
            ),
          ),
        ),
      ),
    );
  }
}
