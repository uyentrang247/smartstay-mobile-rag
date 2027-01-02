import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../core/widgets/empty_state_view.dart';
import '../../../core/widgets/error_retry_view.dart';
import '../models/discovery_models.dart';
import '../viewmodels/discovery_viewmodel.dart';
import 'room_list_view.dart';

class DiscoveryMapView extends StatefulWidget {
  const DiscoveryMapView({super.key});

  @override
  State<DiscoveryMapView> createState() => _DiscoveryMapViewState();
}

class _DiscoveryMapViewState extends State<DiscoveryMapView> {
  final MapController _mapController = MapController();
  final TextEditingController _searchController = TextEditingController();
  final FocusNode _searchFocusNode = FocusNode();
  DiscoveryViewModel? _vm;
  String _lastSyncedAddress = '';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      if (!mounted) return;
      final vm = context.read<DiscoveryViewModel>();
      _attachViewModel(vm);
      await vm.initDiscovery();
      if (mounted) {
        _mapController.move(vm.center, _zoomForRadius(vm.radiusKm));
      }
    });
  }

  double _zoomForRadius(double km) => switch (km) {
        <= 1.0 => 14.5,
        <= 3.0 => 13.5,
        _ => 12.6,
      };

  void _attachViewModel(DiscoveryViewModel vm) {
    if (_vm == vm) return;
    _vm?.removeListener(_onViewModelChanged);
    _vm = vm;
    _vm?.addListener(_onViewModelChanged);
    _syncAddressText(vm.selectedAddress);
  }

  void _onViewModelChanged() {
    final vm = _vm;
    if (!mounted || vm == null) return;
    _syncAddressText(vm.selectedAddress);
  }

  void _syncAddressText(String address) {
    if (address == _lastSyncedAddress) return;
    _lastSyncedAddress = address;
    if (_searchController.text != address) {
      _searchController.value = TextEditingValue(
        text: address,
        selection: TextSelection.collapsed(offset: address.length),
      );
    }
  }

  @override
  void dispose() {
    _vm?.removeListener(_onViewModelChanged);
    _searchController.dispose();
    _searchFocusNode.dispose();
    super.dispose();
  }

  Future<void> _onMapTapped(LatLng latLng) async {
    _searchFocusNode.unfocus();
    final currentZoom = _mapController.camera.zoom;
    _mapController.move(latLng, currentZoom < 14 ? 14 : currentZoom);
    await context.read<DiscoveryViewModel>().selectPointOnMap(latLng);
  }

  Future<void> _onSearchSubmitted(String query) async {
    _searchFocusNode.unfocus();
    final vm = context.read<DiscoveryViewModel>();
    final found = await vm.searchByAddress(query);
    if (!mounted) return;
    if (found && vm.searchSuggestions.isEmpty) {
      _mapController.move(vm.center, 15);
    }
  }

  Future<void> _openGoogleMaps(double lat, double lng) async {
    final uri = Uri.parse(
      'https://www.google.com/maps/dir/?api=1&destination=$lat,$lng&travelmode=driving',
    );
    await launchUrl(uri, mode: LaunchMode.externalApplication);
  }

  Future<void> _callLandlord(String phone) async {
    if (phone.trim().isEmpty) return;
    final uri = Uri.parse('tel:${phone.trim()}');
    await launchUrl(uri);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _attachViewModel(context.read<DiscoveryViewModel>());
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<DiscoveryViewModel>();

    return Column(
      children: [
        // Thanh tìm kiếm địa chỉ (tự động cập nhật khi chạm bản đồ hoặc cho phép nhập tìm)
        Padding(
          padding: const EdgeInsets.fromLTRB(12, 8, 12, 4),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              ValueListenableBuilder<TextEditingValue>(
                valueListenable: _searchController,
                builder: (context, value, _) {
                  return TextField(
                    key: const Key('map_address_search_field'),
                    controller: _searchController,
                    focusNode: _searchFocusNode,
                    textInputAction: TextInputAction.search,
                    onSubmitted: _onSearchSubmitted,
                    decoration: InputDecoration(
                      hintText: 'Nhập địa chỉ hoặc chạm vào bản đồ để chọn...',
                      prefixIcon: Icon(
                        vm.isCustomLocation ? Icons.place : Icons.search,
                        color: vm.isCustomLocation
                            ? Colors.deepOrange
                            : Theme.of(context).colorScheme.primary,
                      ),
                      suffixIcon: (vm.isResolvingAddress || vm.isSearchingAddress)
                          ? const Padding(
                              padding: EdgeInsets.all(12),
                              child: SizedBox(
                                width: 18,
                                height: 18,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              ),
                            )
                          : Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                if (value.text.isNotEmpty)
                                  IconButton(
                                    icon: const Icon(Icons.close, size: 18),
                                    tooltip: 'Xóa',
                                    onPressed: () {
                                      _searchController.clear();
                                      vm.clearSearchSuggestions();
                                    },
                                  ),
                                IconButton(
                                  icon: const Icon(Icons.search),
                                  tooltip: 'Tìm địa chỉ',
                                  onPressed: () =>
                                      _onSearchSubmitted(_searchController.text),
                                ),
                              ],
                            ),
                      isDense: true,
                      contentPadding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 10,
                      ),
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                  );
                },
              ),
              if (vm.searchSuggestions.isNotEmpty)
                Card(
                  margin: const EdgeInsets.only(top: 4),
                  elevation: 3,
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxHeight: 160),
                    child: ListView.separated(
                      shrinkWrap: true,
                      itemCount: vm.searchSuggestions.length,
                      separatorBuilder: (_, _) => const Divider(height: 1),
                      itemBuilder: (context, index) {
                        final place = vm.searchSuggestions[index];
                        return ListTile(
                          dense: true,
                          leading: const Icon(
                            Icons.location_on_outlined,
                            size: 20,
                          ),
                          title: Text(
                            place.displayName,
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(fontSize: 13),
                          ),
                          onTap: () async {
                            _searchFocusNode.unfocus();
                            await vm.selectSearchPlace(place);
                            if (mounted) {
                              _mapController.move(vm.center, 15);
                            }
                          },
                        );
                      },
                    ),
                  ),
                ),
              const SizedBox(height: 6),
              // Thanh chọn tâm (GPS / Mốc ĐH) + bán kính 1/3/5 km
              SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: Row(
                  children: [
                    ChoiceChip(
                      avatar: const Icon(Icons.my_location, size: 16),
                      label: const Text('GPS hiện tại'),
                      selected: vm.isUsingGps,
                      onSelected: (_) async {
                        await vm.useCurrentGps();
                        if (mounted) _mapController.move(vm.center, _zoomForRadius(vm.radiusKm));
                      },
                    ),
                    const SizedBox(width: 8),
                    ...vm.landmarks.map(
                      (landmark) => Padding(
                        padding: const EdgeInsets.only(right: 8),
                        child: ChoiceChip(
                          avatar: const Icon(Icons.school_outlined, size: 16),
                          label: Text(landmark.name),
                          selected: vm.selectedLandmark?.id == landmark.id,
                          onSelected: (_) async {
                            await vm.selectLandmark(landmark);
                            if (mounted) {
                              _mapController.move(vm.center, _zoomForRadius(vm.radiusKm));
                            }
                          },
                        ),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 6),
              Row(
                children: [
                  Expanded(
                    child: SingleChildScrollView(
                      scrollDirection: Axis.horizontal,
                      child: Row(
                        children: [
                          const Text('Bán kính:', style: TextStyle(fontWeight: FontWeight.w600)),
                          const SizedBox(width: 8),
                          for (final km in [1.0, 3.0, 5.0])
                            Padding(
                              padding: const EdgeInsets.only(right: 8),
                              child: ChoiceChip(
                                label: Text('${km.toInt()} km'),
                                selected: vm.radiusKm == km,
                                onSelected: (_) async {
                                  await vm.changeRadius(km);
                                  if (mounted) _mapController.move(vm.center, _zoomForRadius(km));
                                },
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),
                  IconButton(
                    icon: const Icon(Icons.refresh),
                    tooltip: 'Tải lại',
                    onPressed: vm.reloadNearby,
                  ),
                ],
              ),
              if (vm.gpsNotice != null)
                Padding(
                  padding: const EdgeInsets.only(bottom: 4),
                  child: Text(
                    vm.gpsNotice!,
                    style: TextStyle(fontSize: 12, color: Colors.orange.shade800),
                  ),
                ),
            ],
          ),
        ),

        // Bản đồ flutter_map nhiều ghim + vòng tròn bán kính (hỗ trợ chạm trực tiếp để chọn điểm tìm kiếm)
        SizedBox(
          height: 250,
          child: Stack(
            children: [
              FlutterMap(
                mapController: _mapController,
                options: MapOptions(
                  initialCenter: vm.center,
                  initialZoom: _zoomForRadius(vm.radiusKm),
                  onTap: (_, latLng) => _onMapTapped(latLng),
                ),
                children: [
                  TileLayer(
                    urlTemplate: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
                    userAgentPackageName: 'com.smartstay.rental_management_app',
                  ),
                  CircleLayer(
                    circles: [
                      CircleMarker(
                        point: vm.center,
                        radius: vm.radiusKm * 1000,
                        useRadiusInMeter: true,
                        color: (vm.isCustomLocation ? Colors.deepOrange : Colors.teal)
                            .withValues(alpha: 0.12),
                        borderColor: (vm.isCustomLocation ? Colors.deepOrange : Colors.teal)
                            .withValues(alpha: 0.50),
                        borderStrokeWidth: 1.5,
                      ),
                    ],
                  ),
                  MarkerLayer(
                    markers: [
                      // Ghim tâm tìm kiếm
                      Marker(
                        point: vm.center,
                        width: 44,
                        height: 44,
                        child: vm.isCustomLocation
                            ? Container(
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.9),
                                  shape: BoxShape.circle,
                                  boxShadow: const [
                                    BoxShadow(
                                      color: Colors.black26,
                                      blurRadius: 4,
                                      offset: Offset(0, 2),
                                    ),
                                  ],
                                ),
                                child: const Icon(
                                  Icons.place,
                                  color: Colors.deepOrange,
                                  size: 32,
                                ),
                              )
                            : const Icon(
                                Icons.my_location,
                                color: Colors.blue,
                                size: 30,
                              ),
                      ),
                      // Ghim các khu trọ
                      ...vm.hostels.map((hostel) {
                        final isSelected = vm.selectedHostelId == hostel.id;
                        return Marker(
                          point: LatLng(hostel.latitude, hostel.longitude),
                          width: 48,
                          height: 48,
                          child: GestureDetector(
                            onTap: () {
                              vm.focusHostel(hostel.id);
                              _mapController.move(
                                LatLng(hostel.latitude, hostel.longitude),
                                16,
                              );
                            },
                            child: Icon(
                              Icons.location_on,
                              color: isSelected ? Colors.red : Colors.teal,
                              size: isSelected ? 42 : 34,
                            ),
                          ),
                        );
                      }),
                    ],
                  ),
                ],
              ),
              Positioned(
                left: 10,
                top: 10,
                child: IgnorePointer(
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                    decoration: BoxDecoration(
                      color: Colors.white.withValues(alpha: 0.92),
                      borderRadius: BorderRadius.circular(16),
                      boxShadow: const [BoxShadow(color: Colors.black12, blurRadius: 4)],
                    ),
                    child: Text(
                      'Tìm thấy ${vm.hostels.length} khu trọ (${vm.radiusKm.toInt()} km)',
                      style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                    ),
                  ),
                ),
              ),
              Positioned(
                left: 8,
                bottom: 8,
                child: IgnorePointer(
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                    decoration: BoxDecoration(
                      color: Colors.black.withValues(alpha: 0.65),
                      borderRadius: BorderRadius.circular(16),
                    ),
                    child: const Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Icon(Icons.touch_app, color: Colors.white, size: 14),
                        SizedBox(width: 4),
                        Text(
                          'Chạm vào bản đồ để chọn vị trí',
                          style: TextStyle(color: Colors.white, fontSize: 11),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              Positioned(
                right: 10,
                bottom: 10,
                child: FloatingActionButton.small(
                  heroTag: 'recenter_map_btn',
                  tooltip: 'Về tâm tìm kiếm',
                  onPressed: () => _mapController.move(vm.center, _zoomForRadius(vm.radiusKm)),
                  child: const Icon(Icons.center_focus_strong),
                ),
              ),
              if (vm.isLoadingMap)
                const Positioned.fill(
                  child: ColoredBox(
                    color: Colors.black12,
                    child: Center(child: CircularProgressIndicator()),
                  ),
                ),
            ],
          ),
        ),

        // Danh sách thẻ nhà trọ xếp từ gần đến xa
        Expanded(
          child: vm.errorMessage != null
              ? ErrorRetryView(
                  message: vm.errorMessage!,
                  onRetry: vm.reloadNearby,
                )
              : vm.hostels.isEmpty && !vm.isLoadingMap
                  ? const EmptyStateView(
                      icon: Icons.location_off_outlined,
                      title: 'Chưa có nhà trọ phù hợp',
                      message: 'Không tìm thấy nhà trọ nào trong bán kính đã chọn.',
                    )
                  : ListView.builder(
                      padding: const EdgeInsets.all(12),
                      itemCount: vm.hostels.length,
                      itemBuilder: (context, index) {
                        final hostel = vm.hostels[index];
                        final isSelected = vm.selectedHostelId == hostel.id;
                        return _HostelCard(
                          hostel: hostel,
                          isSelected: isSelected,
                          onTap: () {
                            vm.focusHostel(hostel.id);
                            _mapController.move(
                              LatLng(hostel.latitude, hostel.longitude),
                              16,
                            );
                          },
                          onDirections: () => _openGoogleMaps(hostel.latitude, hostel.longitude),
                          onCall: () => _callLandlord(hostel.phone),
                          onViewRooms: () {
                            Navigator.of(context).push(
                              MaterialPageRoute(
                                builder: (_) => RoomListView(
                                  hostelId: hostel.id,
                                  hostelName: hostel.name,
                                ),
                              ),
                            );
                          },
                        );
                      },
                    ),
        ),
      ],
    );
  }
}

class _HostelCard extends StatelessWidget {
  const _HostelCard({
    required this.hostel,
    required this.isSelected,
    required this.onTap,
    required this.onDirections,
    required this.onCall,
    required this.onViewRooms,
  });

  final NearbyHostelModel hostel;
  final bool isSelected;
  final VoidCallback onTap;
  final VoidCallback onDirections;
  final VoidCallback onCall;
  final VoidCallback onViewRooms;

  @override
  Widget build(BuildContext context) {
    final priceText = hostel.minRent != null
        ? 'Từ ${formatVnd(hostel.minRent!)}/tháng'
        : 'Chưa có phòng trống';

    return Card(
      elevation: isSelected ? 4 : 1,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(
          color: isSelected ? Theme.of(context).colorScheme.primary : Colors.grey.shade300,
          width: isSelected ? 1.8 : 1,
        ),
      ),
      margin: const EdgeInsets.only(bottom: 10),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      hostel.name,
                      style: const TextStyle(fontSize: 16, fontWeight: FontWeight.bold),
                    ),
                  ),
                  Chip(
                    label: Text('${hostel.distanceKm.toStringAsFixed(2)} km'),
                    visualDensity: VisualDensity.compact,
                  ),
                ],
              ),
              const SizedBox(height: 4),
              Text(hostel.address, style: TextStyle(color: Colors.grey.shade700)),
              const SizedBox(height: 6),
              Row(
                children: [
                  Text(
                    'Trống ${hostel.availableRoomCount} phòng',
                    style: const TextStyle(color: Colors.teal, fontWeight: FontWeight.w600),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Text(
                      priceText,
                      style: const TextStyle(fontWeight: FontWeight.w500),
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 4),
              Text(
                'Điện ${formatVnd(hostel.electricityPrice)}/kWh • '
                'Nước ${formatVnd(hostel.waterPrice)}/m³ • '
                'DV ${hostel.serviceFee > 0 ? '${formatVnd(hostel.serviceFee)}/tháng' : 'Miễn phí'}',
                style: TextStyle(fontSize: 12, color: Colors.grey.shade700),
              ),
              const SizedBox(height: 10),
              Wrap(
                spacing: 8,
                runSpacing: 6,
                children: [
                  OutlinedButton.icon(
                    onPressed: onDirections,
                    icon: const Icon(Icons.directions, size: 18),
                    label: const Text('Chỉ đường'),
                  ),
                  OutlinedButton.icon(
                    onPressed: onCall,
                    icon: const Icon(Icons.phone, size: 18),
                    label: const Text('Gọi chủ trọ'),
                  ),
                  FilledButton.icon(
                    onPressed: onViewRooms,
                    icon: const Icon(Icons.meeting_room_outlined, size: 18),
                    label: const Text('Xem phòng'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
