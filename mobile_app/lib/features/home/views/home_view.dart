import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../../../core/network/api_client.dart';
import '../../../core/session/session_store.dart';
import '../../discovery/repositories/discovery_repository.dart';
import '../../discovery/viewmodels/discovery_viewmodel.dart';
import '../../discovery/views/discovery_map_view.dart';
import '../../hostel_management/repositories/hostel_management_repository.dart';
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
    Widget? bottomBar;

    if (isLandlord) {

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
<<<<<<< HEAD

      body = RoomManagementView(key: ValueKey(session.token));

=======
      bottomBar = NavigationBar(
        selectedIndex: 0,
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        onDestinationSelected: (index) {
          switch (index) {
            case 1:
              context.push('/contracts');
            case 2:
              context.push('/billing/meters');
            case 3:
              context.push('/billing/invoices');
            case 4:
              context.push('/knowledge');
          }
        },
        destinations: const [
          NavigationDestination(
            icon: Icon(Icons.meeting_room_outlined),
            selectedIcon: Icon(Icons.meeting_room),
            label: 'Phòng',
          ),
          NavigationDestination(
            icon: Icon(Icons.description_outlined),
            selectedIcon: Icon(Icons.description),
            label: 'Hợp đồng',
          ),
          NavigationDestination(
            icon: Icon(Icons.electric_meter_outlined),
            selectedIcon: Icon(Icons.electric_meter),
            label: 'Điện nước',
          ),
          NavigationDestination(
            icon: Icon(Icons.receipt_long_outlined),
            selectedIcon: Icon(Icons.receipt_long),
            label: 'Hóa đơn',
          ),
          NavigationDestination(
            icon: Icon(Icons.menu_book_outlined),
            selectedIcon: Icon(Icons.menu_book),
            label: 'Nội quy',
          ),
        ],
      );
>>>>>>> origin/dev
    } else if (isTenantWithContract) {
      body = ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Card(
            child: ListTile(
              leading: Icon(Icons.description_outlined,
                  color: Theme.of(context).colorScheme.primary),
              title: const Text('Hợp đồng của tôi'),
              subtitle: const Text('Xem chi tiết phòng thuê và người ở ghép'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/contracts'),
            ),
          ),
          const SizedBox(height: 8),
          Card(
            child: ListTile(
              leading: Icon(Icons.receipt_long_outlined,
                  color: Theme.of(context).colorScheme.primary),
              title: const Text('Hóa đơn & VietQR'),
              subtitle: const Text('Xem tiền điện nước hàng tháng và mã QR thanh toán'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/billing/invoices'),
            ),
          ),
          const SizedBox(height: 8),
          Card(
            child: ListTile(
              leading: Icon(Icons.forum_outlined,
                  color: Theme.of(context).colorScheme.primary),
              title: const Text('Hỏi đáp nội quy'),
              subtitle: const Text('Tra cứu nội quy khu trọ bằng chữ hoặc giọng nói'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/chat'),
            ),
          ),
        ],
      );
      bottomBar = NavigationBar(
        selectedIndex: 0,
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        onDestinationSelected: (index) {
          switch (index) {
            case 1:
              context.push('/contracts');
            case 2:
              context.push('/billing/invoices');
            case 3:
              context.push('/chat');
          }
        },
        destinations: const [
          NavigationDestination(
            icon: Icon(Icons.home_outlined),
            selectedIcon: Icon(Icons.home),
            label: 'Trang chủ',
          ),
          NavigationDestination(
            icon: Icon(Icons.description_outlined),
            selectedIcon: Icon(Icons.description),
            label: 'Hợp đồng',
          ),
          NavigationDestination(
            icon: Icon(Icons.receipt_long_outlined),
            selectedIcon: Icon(Icons.receipt_long),
            label: 'Hóa đơn',
          ),
          NavigationDestination(
            icon: Icon(Icons.forum_outlined),
            selectedIcon: Icon(Icons.forum),
            label: 'Hỏi đáp',
          ),
        ],
      );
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
      bottomBar = NavigationBar(
        selectedIndex: 0,
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        onDestinationSelected: (index) {
          if (index == 1) {
            context.push('/guest-chat');
          }
        },
        destinations: const [
          NavigationDestination(
            icon: Icon(Icons.map_outlined),
            selectedIcon: Icon(Icons.map),
            label: 'Bản đồ',
          ),
          NavigationDestination(
            icon: Icon(Icons.forum_outlined),
            selectedIcon: Icon(Icons.forum),
            label: 'Tư vấn',
          ),
        ],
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
      bottomNavigationBar: bottomBar,
    );
  }
}