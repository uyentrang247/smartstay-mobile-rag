import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/features/discovery/models/discovery_models.dart';
import 'package:rental_management_app/features/discovery/repositories/discovery_repository.dart';
import 'package:rental_management_app/features/discovery/viewmodels/discovery_viewmodel.dart';
import 'package:rental_management_app/features/discovery/views/discovery_map_view.dart';

class _FakeDiscoveryRepository extends DiscoveryRepository {
  _FakeDiscoveryRepository() : super(ApiClient(SessionStore()));

  String nextReverseAddress = '170 An Dương Vương, Nguyễn Văn Cừ, Quy Nhơn';
  List<GeocodedPlace> nextSearchResults = const [];
  LatLng? lastQueriedNearbyCenter;

  @override
  Future<GpsLocationResult> getCurrentLocationSafe() async {
    return GpsLocationResult(
      point: DiscoveryRepository.defaultQuyNhon,
      usedFallback: false,
    );
  }

  @override
  Future<List<LandmarkModel>> fetchLandmarks() async => [
        LandmarkModel(
          id: 1,
          name: 'ĐH Quy Nhơn',
          latitude: 13.7590,
          longitude: 109.2190,
        ),
      ];

  @override
  Future<List<NearbyHostelModel>> fetchNearbyHostels({
    required double lat,
    required double lng,
    required double radiusKm,
  }) async {
    lastQueriedNearbyCenter = LatLng(lat, lng);
    return [
      NearbyHostelModel(
        id: 10,
        name: 'Nhà trọ An Khang',
        address: '12 Nguyễn Huệ, Quy Nhơn',
        phone: '0901234567',
        latitude: lat + 0.001,
        longitude: lng + 0.001,
        distanceKm: 0.15,
        availableRoomCount: 3,
        minRent: 1800000,
      ),
    ];
  }

  @override
  Future<String> reverseGeocode(LatLng point) async => nextReverseAddress;

  @override
  Future<List<GeocodedPlace>> searchPlaces(String query) async =>
      nextSearchResults;
}

void main() {
  test('formatNominatimAddress builds clean Vietnamese address', () {
    const point = LatLng(13.7590, 109.2190);
    final formatted = DiscoveryRepository.formatNominatimAddress(
      {
        'name': 'Đại học Quy Nhơn',
        'display_name':
            'Đại học Quy Nhơn, 170, An Dương Vương, Nguyễn Văn Cừ, Quy Nhơn, Bình Định, Việt Nam',
        'address': {
          'house_number': '170',
          'road': 'An Dương Vương',
          'suburb': 'Phường Nguyễn Văn Cừ',
          'city': 'Thành phố Quy Nhơn',
        },
      },
      point,
    );

    expect(
      formatted,
      'Đại học Quy Nhơn, 170 An Dương Vương, Phường Nguyễn Văn Cừ, Thành phố Quy Nhơn',
    );
  });

  test('selectPointOnMap updates center, resolves address, and reloads hostels', () async {
    final repo = _FakeDiscoveryRepository()
      ..nextReverseAddress = '45 Lê Hồng Phong, Quy Nhơn';
    final vm = DiscoveryViewModel(repo);

    const tapped = LatLng(13.7701, 109.2255);
    await vm.selectPointOnMap(tapped);

    expect(vm.center, tapped);
    expect(vm.isCustomLocation, isTrue);
    expect(vm.isUsingGps, isFalse);
    expect(vm.selectedAddress, '45 Lê Hồng Phong, Quy Nhơn');
    expect(repo.lastQueriedNearbyCenter, tapped);
    expect(vm.hostels.length, 1);
  });

  testWidgets('Tapping on map fills search bar with resolved address automatically', (
    WidgetTester tester,
  ) async {
    final repo = _FakeDiscoveryRepository()
      ..nextReverseAddress = '170 An Dương Vương, Nguyễn Văn Cừ, Quy Nhơn';
    final vm = DiscoveryViewModel(repo);

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ChangeNotifierProvider<DiscoveryViewModel>.value(
            value: vm,
            child: const DiscoveryMapView(),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    // Update address for the tap event
    repo.nextReverseAddress = '88 Xuân Diệu, Hải Cảng, Quy Nhơn';

    final mapFinder = find.byType(FlutterMap);
    expect(mapFinder, findsOneWidget);

    // Tap an open area of the map away from any hostel marker
    await tester.tapAt(tester.getTopLeft(mapFinder) + const Offset(40, 40));
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();

    final field = tester.widget<TextField>(
      find.byKey(const Key('map_address_search_field')),
    );
    expect(field.controller?.text, '88 Xuân Diệu, Hải Cảng, Quy Nhơn');
    expect(vm.isCustomLocation, isTrue);
  });
}
