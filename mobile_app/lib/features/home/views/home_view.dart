import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../../../core/session/session_store.dart';
import '../../discovery/views/discovery_map_view.dart';
import '../../hostel_management/views/room_management_view.dart';

class HomeView extends StatelessWidget {
  const HomeView({super.key});

  @override
  Widget build(BuildContext context) {
    final session = context.watch<SessionStore>();
    final isLandlord = session.role == 'LANDLORD';
    final isTenantWithContract = session.activeContract;
    final title = isLandlord
        ? 'Quản lý khu trọ'
        : isTenantWithContract
            ? 'Khách thuê'
            : 'Tìm phòng trọ';

    Widget body;
    if (isLandlord) {
      body = const RoomManagementView();
    } else if (isTenantWithContract) {
      body = const Center(child: Text('Trang chủ Khách thuê'));
    } else {
      body = const DiscoveryMapView();
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(title),
        actions: [
          if (!session.isLoggedIn)
            TextButton.icon(
              onPressed: () => context.go('/login'),
              icon: const Icon(Icons.login),
              label: const Text('Đăng nhập'),
            ),
          if (session.isLoggedIn)
            IconButton(
              onPressed: () => context.go('/profile'),
              icon: const Icon(Icons.person_outline),
              tooltip: 'Hồ sơ',
            ),
          if (session.activeContract || isLandlord)
            const IconButton(
              onPressed: null,
              icon: Icon(Icons.notifications_outlined),
              tooltip: 'Thông báo',
            ),
          if (session.isLoggedIn)
            IconButton(
              onPressed: () => context.read<SessionStore>().signOut(),
              icon: const Icon(Icons.logout),
              tooltip: 'Đăng xuất',
            ),
        ],
      ),
      body: body,
    );
  }
}
