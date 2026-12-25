import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../../../core/network/api_client.dart';
import '../../../core/session/session_store.dart';
import '../../discovery/repositories/discovery_repository.dart';
import '../../discovery/viewmodels/discovery_viewmodel.dart';
import '../../discovery/views/discovery_map_view.dart';
<<<<<<< HEAD
import '../../hostel_management/repositories/hostel_management_repository.dart';
=======
>>>>>>> bf5316e (feat(tran): hoan thien map, chi tiet phong, loc phong va co lap da chu tro)
import '../../hostel_management/viewmodels/hostel_management_viewmodel.dart';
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
<<<<<<< HEAD
      final existing =
          Provider.of<HostelManagementViewModel?>(context, listen: false);
      body = existing != null
          ? const RoomManagementView()
          : ChangeNotifierProvider(
              create: (ctx) => HostelManagementViewModel(
                HostelManagementRepository(
                  ApiClient(ctx.read<SessionStore>()),
                ),
              ),
              child: const RoomManagementView(),
            );
=======
      body = RoomManagementView(key: ValueKey(session.token));
>>>>>>> bf5316e (feat(tran): hoan thien map, chi tiet phong, loc phong va co lap da chu tro)
    } else if (isTenantWithContract) {
      body = const Center(child: Text('Trang chủ Khách thuê'));
    } else {
      final existing =
          Provider.of<DiscoveryViewModel?>(context, listen: false);
      body = existing != null
          ? const DiscoveryMapView()
          : ChangeNotifierProvider(
              create: (ctx) => DiscoveryViewModel(
                DiscoveryRepository(
                  ApiClient(ctx.read<SessionStore>()),
                ),
              ),
              child: const DiscoveryMapView(),
            );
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
              onPressed: () {
                context.read<HostelManagementViewModel>().clear();
                context.read<SessionStore>().signOut();
              },
              icon: const Icon(Icons.logout),
              tooltip: 'Đăng xuất',
            ),
        ],
      ),
      body: body,
    );
  }
}
