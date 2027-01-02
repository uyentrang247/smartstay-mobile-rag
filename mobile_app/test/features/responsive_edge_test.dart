import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:image_picker/image_picker.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import 'package:rental_management_app/core/network/api_client.dart';
import 'package:rental_management_app/core/session/session_store.dart';
import 'package:rental_management_app/core/widgets/empty_state_view.dart';
import 'package:rental_management_app/core/widgets/error_retry_view.dart';
import 'package:rental_management_app/features/discovery/models/discovery_models.dart';
import 'package:rental_management_app/features/discovery/repositories/discovery_repository.dart';
import 'package:rental_management_app/features/discovery/viewmodels/discovery_viewmodel.dart';
import 'package:rental_management_app/features/discovery/views/discovery_map_view.dart';
import 'package:rental_management_app/features/discovery/views/room_detail_view.dart';
import 'package:rental_management_app/features/discovery/views/room_list_view.dart';
import 'package:rental_management_app/features/hostel_management/models/hostel_management_models.dart';
import 'package:rental_management_app/features/hostel_management/repositories/hostel_management_repository.dart';
import 'package:rental_management_app/features/hostel_management/viewmodels/hostel_management_viewmodel.dart';
import 'package:rental_management_app/features/hostel_management/views/hostel_edit_view.dart';
import 'package:rental_management_app/features/hostel_management/views/room_form_view.dart';
import 'package:rental_management_app/features/hostel_management/views/room_management_view.dart';

class _FakeDiscoveryRepo extends DiscoveryRepository {
  _FakeDiscoveryRepo() : super(ApiClient(SessionStore()));

  bool denyGps = false;
  bool failNetwork = false;
  bool returnEmpty = false;

  @override
  Future<GpsLocationResult> getCurrentLocationSafe() async {
    if (denyGps) {
      return GpsLocationResult(
        point: DiscoveryRepository.defaultQuyNhon,
        usedFallback: true,
        notice: 'Chưa cấp quyền GPS. Đang dùng tâm mặc định TP. Quy Nhơn.',
      );
    }
    return GpsLocationResult(
      point: DiscoveryRepository.defaultQuyNhon,
      usedFallback: false,
    );
  }

  @override
  Future<List<LandmarkModel>> fetchLandmarks() async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    return [
      LandmarkModel(
        id: 1,
        name: 'ĐH Quy Nhơn',
        latitude: 13.7590,
        longitude: 109.2190,
      ),
      LandmarkModel(
        id: 2,
        name: 'ĐH FPT Quy Nhơn',
        latitude: 13.8040,
        longitude: 109.2192,
      ),
    ];
  }

  @override
  Future<List<NearbyHostelModel>> fetchNearbyHostels({
    required double lat,
    required double lng,
    required double radiusKm,
  }) async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    if (returnEmpty) return [];
    return [
      NearbyHostelModel(
        id: 10,
        name: 'Khu trọ Sinh Viên SmartStay Quy Nhơn Trung Tâm',
        address: '170 An Dương Vương, Phường Nguyễn Văn Cừ, TP. Quy Nhơn',
        phone: '0901234567',
        latitude: 13.7600,
        longitude: 109.2200,
        distanceKm: 0.35,
        availableRoomCount: 4,
        minRent: 1800000,
        electricityPrice: 3500,
        waterPrice: 15000,
        serviceFee: 100000,
      ),
    ];
  }

  @override
  Future<List<RoomSummaryModel>> fetchAvailableRooms({
    int? hostelId,
    double? minRent,
    double? maxRent,
    int? floor,
    int? minCapacity,
  }) async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    if (returnEmpty) return [];
    return [
      RoomSummaryModel(
        id: 101,
        hostelId: 10,
        hostelName: 'Khu trọ SmartStay',
        code: 'P101-VIP-BANCONG',
        floor: 1,
        area: 25,
        rent: 2400000,
        deposit: 2400000,
        capacity: 2,
        amenities: 'Máy lạnh, Wi-Fi, Gác lửng, Ban công thoáng mát',
        status: 'AVAILABLE',
        thumbnailPath: null,
        images: const [],
      ),
    ];
  }

  @override
  Future<RoomDetailModel> fetchRoomDetail(int roomId) async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    return RoomDetailModel(
      id: roomId,
      hostelName: 'Khu trọ Sinh Viên SmartStay Quy Nhơn',
      hostelAddress: '170 An Dương Vương, Phường Nguyễn Văn Cừ, TP. Quy Nhơn',
      hostelPhone: '0901234567',
      latitude: 13.7600,
      longitude: 109.2200,
      electricityPrice: 3500,
      waterPrice: 15000,
      serviceFee: 100000,
      code: 'P101',
      floor: 1,
      area: 25,
      rent: 2400000,
      deposit: 2400000,
      capacity: 2,
      amenities: 'Máy lạnh, Wi-Fi, Gác lửng, Giữ xe miễn phí, Camera an ninh',
      status: 'AVAILABLE',
      images: const [],
    );
  }

  @override
  Future<String> reverseGeocode(LatLng point) async =>
      '170 An Dương Vương, Nguyễn Văn Cừ, Quy Nhơn';
}

class _FakeHostelManagementRepo extends HostelManagementRepository {
  _FakeHostelManagementRepo() : super(ApiClient(SessionStore()));

  bool failNetwork = false;
  bool denyGps = false;

  @override
  Future<MyHostelModel> fetchMyHostel() async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    return MyHostelModel(
      id: 1,
      name: 'Khu trọ Bình An SmartStay Quy Nhơn',
      address: '170 An Dương Vương, Nguyễn Văn Cừ, Quy Nhơn',
      phone: '0901234567',
      latitude: 13.7590,
      longitude: 109.2190,
      electricityPrice: 3500,
      waterPrice: 15000,
      serviceFee: 100000,
    );
  }

  @override
  Future<List<RoomSummaryModel>> fetchMyRooms() async {
    if (failNetwork) throw Exception('Mất kết nối mạng');
    return [
      RoomSummaryModel(
        id: 1,
        hostelId: 1,
        hostelName: 'Khu trọ Bình An',
        code: 'P101-SUPER-LONG-CODE',
        floor: 1,
        area: 22,
        rent: 2200000,
        deposit: 2200000,
        capacity: 2,
        amenities: 'Máy lạnh, Wi-Fi',
        status: 'AVAILABLE',
        thumbnailPath: null,
        images: const [],
      ),
      RoomSummaryModel(
        id: 2,
        hostelId: 1,
        hostelName: 'Khu trọ Bình An',
        code: 'P201',
        floor: 2,
        area: 24,
        rent: 2500000,
        deposit: 2500000,
        capacity: 2,
        amenities: 'Ban công, Gác lửng',
        status: 'OCCUPIED',
        thumbnailPath: null,
        images: const [],
      ),
    ];
  }

  @override
  Future<({double lat, double lng})> getCurrentGpsOneTap() async {
    if (denyGps) {
      throw Exception('Bạn chưa cấp quyền vị trí cho ứng dụng.');
    }
    return (lat: 13.7590, lng: 109.2190);
  }
}

class _PermissionDeniedImagePicker extends ImagePicker {
  @override
  Future<List<XFile>> pickMultiImage({
    double? maxWidth,
    double? maxHeight,
    int? imageQuality,
    int? limit,
    bool requestFullMetadata = true,
  }) async {
    throw PlatformException(
      code: 'photo_access_denied',
      message: 'User denied photo library access',
    );
  }

  @override
  Future<XFile?> pickImage({
    required ImageSource source,
    double? maxWidth,
    double? maxHeight,
    int? imageQuality,
    CameraDevice preferredCameraDevice = CameraDevice.rear,
    bool requestFullMetadata = true,
  }) async {
    throw PlatformException(
      code: 'camera_access_denied',
      message: 'User denied camera access',
    );
  }
}

Future<void> _setScreenSize(WidgetTester tester, Size size) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1.0;
  addTearDown(() {
    tester.view.resetPhysicalSize();
    tester.view.resetDevicePixelRatio();
  });
}

void main() {
  // 2 kích thước màn hình tiêu chuẩn: Màn nhỏ (320x568) & Màn lớn (430x932)
  const smallPhone = Size(320, 568);
  const largePhone = Size(430, 932);

  group('Responsive check (0 RenderFlex overflow on small & large screens)', () {
    for (final entry in [('Small 320x568', smallPhone), ('Large 430x932', largePhone)]) {
      final label = entry.$1;
      final size = entry.$2;

      testWidgets('DiscoveryMapView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = DiscoveryViewModel(_FakeDiscoveryRepo());
        await tester.pumpWidget(
          MaterialApp(
            home: Scaffold(
              body: ChangeNotifierProvider.value(
                value: vm,
                child: const DiscoveryMapView(),
              ),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });

      testWidgets('RoomListView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = DiscoveryViewModel(_FakeDiscoveryRepo());
        await tester.pumpWidget(
          MaterialApp(
            home: ChangeNotifierProvider.value(
              value: vm,
              child: const RoomListView(hostelId: 10, hostelName: 'Khu trọ SmartStay'),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });

      testWidgets('RoomDetailView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = DiscoveryViewModel(_FakeDiscoveryRepo());
        await tester.pumpWidget(
          MaterialApp(
            home: ChangeNotifierProvider.value(
              value: vm,
              child: const RoomDetailView(roomId: 101),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });

      testWidgets('RoomManagementView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = HostelManagementViewModel(_FakeHostelManagementRepo());
        await tester.pumpWidget(
          MaterialApp(
            home: ChangeNotifierProvider.value(
              value: vm,
              child: const RoomManagementView(),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });

      testWidgets('RoomFormView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = HostelManagementViewModel(_FakeHostelManagementRepo());
        await tester.pumpWidget(
          MaterialApp(
            home: ChangeNotifierProvider.value(
              value: vm,
              child: const RoomFormView(),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });

      testWidgets('HostelEditView renders cleanly on $label', (tester) async {
        await _setScreenSize(tester, size);
        final vm = HostelManagementViewModel(_FakeHostelManagementRepo());
        await vm.loadAll();
        await tester.pumpWidget(
          MaterialApp(
            home: ChangeNotifierProvider.value(
              value: vm,
              child: const HostelEditView(),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
      });
    }
  });

  group('Edge cases: GPS denied, offline ErrorRetryView, EmptyStateView, Camera/Gallery denied', () {
    testWidgets('DiscoveryMapView handles GPS denied gracefully without crash', (tester) async {
      await _setScreenSize(tester, smallPhone);
      final repo = _FakeDiscoveryRepo()..denyGps = true;
      final vm = DiscoveryViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: ChangeNotifierProvider.value(
              value: vm,
              child: const DiscoveryMapView(),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.textContaining('Chưa cấp quyền GPS'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });

    testWidgets('DiscoveryMapView shows ErrorRetryView on network error and recovers on retry', (
      tester,
    ) async {
      await _setScreenSize(tester, largePhone);
      final repo = _FakeDiscoveryRepo()..failNetwork = true;
      final vm = DiscoveryViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: ChangeNotifierProvider.value(
              value: vm,
              child: const DiscoveryMapView(),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byType(ErrorRetryView), findsOneWidget);

      // Mạng có lại -> bấm "Thử lại"
      repo.failNetwork = false;
      await tester.tap(find.text('Thử lại'));
      await tester.pumpAndSettle();

      expect(find.byType(ErrorRetryView), findsNothing);
      expect(find.textContaining('SmartStay'), findsOneWidget);
    });

    testWidgets('DiscoveryMapView shows EmptyStateView when no hostels in radius', (tester) async {
      await _setScreenSize(tester, largePhone);
      final repo = _FakeDiscoveryRepo()..returnEmpty = true;
      final vm = DiscoveryViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: ChangeNotifierProvider.value(
              value: vm,
              child: const DiscoveryMapView(),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byType(EmptyStateView), findsOneWidget);
    });

    testWidgets('RoomDetailView shows ErrorRetryView on network failure', (tester) async {
      await _setScreenSize(tester, smallPhone);
      final repo = _FakeDiscoveryRepo()..failNetwork = true;
      final vm = DiscoveryViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: ChangeNotifierProvider.value(
            value: vm,
            child: const RoomDetailView(roomId: 101),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byType(ErrorRetryView), findsOneWidget);
    });

    testWidgets('RoomListView shows ErrorRetryView on network failure', (tester) async {
      await _setScreenSize(tester, smallPhone);
      final repo = _FakeDiscoveryRepo()..failNetwork = true;
      final vm = DiscoveryViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: ChangeNotifierProvider.value(
            value: vm,
            child: const RoomListView(hostelId: 10, hostelName: 'Trọ A'),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byType(ErrorRetryView), findsOneWidget);
    });

    testWidgets('RoomManagementView shows ErrorRetryView on network failure', (tester) async {
      await _setScreenSize(tester, smallPhone);
      final repo = _FakeHostelManagementRepo()..failNetwork = true;
      final vm = HostelManagementViewModel(repo);

      await tester.pumpWidget(
        MaterialApp(
          home: ChangeNotifierProvider.value(
            value: vm,
            child: const RoomManagementView(),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byType(ErrorRetryView), findsOneWidget);
    });

    testWidgets('RoomFormView catches PlatformException when Camera/Gallery permission denied', (
      tester,
    ) async {
      await _setScreenSize(tester, smallPhone);
      final vm = HostelManagementViewModel(_FakeHostelManagementRepo());

      await tester.pumpWidget(
        MaterialApp(
          home: ChangeNotifierProvider.value(
            value: vm,
            child: RoomFormView(imagePicker: _PermissionDeniedImagePicker()),
          ),
        ),
      );
      await tester.pumpAndSettle();

      // Scroll down to make media buttons visible on small screen
      await tester.scrollUntilVisible(find.text('Chụp ảnh'), 200);
      await tester.tap(find.text('Chụp ảnh'));
      await tester.pumpAndSettle();

      expect(find.textContaining('quyền Camera'), findsOneWidget);
      expect(tester.takeException(), isNull);

      await tester.tap(find.text('Chọn nhiều ảnh'));
      await tester.pumpAndSettle();

      expect(find.textContaining('quyền Thư viện ảnh'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });

    testWidgets('HostelEditView handles one-tap GPS denied without crash', (tester) async {
      await _setScreenSize(tester, smallPhone);
      final repo = _FakeHostelManagementRepo()..denyGps = true;
      final vm = HostelManagementViewModel(repo);
      await vm.loadAll();

      await tester.pumpWidget(
        MaterialApp(
          home: ChangeNotifierProvider.value(
            value: vm,
            child: const HostelEditView(),
          ),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.text('Dùng vị trí hiện tại'));
      await tester.pumpAndSettle();

      expect(find.textContaining('chưa cấp quyền vị trí'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  });
}
