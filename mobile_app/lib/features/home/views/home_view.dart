import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../../notifications/views/notification_bell.dart';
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
    } else if (isTenantWithContract) {
      final primary = Theme.of(context).colorScheme.primary;
      body = ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Container(
            padding: const EdgeInsets.all(18),
            decoration: BoxDecoration(
              color: primary,
              borderRadius: BorderRadius.circular(16),
            ),
            child: Row(
              children: [
                const CircleAvatar(
                  radius: 24,
                  backgroundColor: Colors.white24,
                  child: Icon(Icons.home_rounded, color: Colors.white, size: 26),
                ),
                const SizedBox(width: 14),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Xin chào, Khách thuê',
                        style: TextStyle(
                          color: Colors.white,
                          fontSize: 17,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                      const SizedBox(height: 4),
                      Text(
                        'Hợp đồng đang hiệu lực · SmartStay',
                        style: TextStyle(
                          color: Colors.white.withValues(alpha: 0.88),
                          fontSize: 13,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 18),
          const Text(
            'Chức năng chính',
            style: TextStyle(
              fontSize: 15,
              fontWeight: FontWeight.w700,
              color: Color(0xFF18201D),
            ),
          ),
          const SizedBox(height: 10),
          GridView.count(
            crossAxisCount: 2,
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            mainAxisSpacing: 10,
            crossAxisSpacing: 10,
            childAspectRatio: 1.22,
            children: [
              _QuickActionTile(
                icon: Icons.description_outlined,
                color: primary,
                title: 'Hợp đồng',
                subtitle: 'Phòng thuê & ở ghép',
                onTap: () => context.push('/contracts'),
              ),
              _QuickActionTile(
                icon: Icons.receipt_long_outlined,
                color: const Color(0xFF1D4ED8),
                title: 'Hóa đơn & QR',
                subtitle: 'Điện nước & VietQR',
                onTap: () => context.push('/billing/invoices'),
              ),
              _QuickActionTile(
                icon: Icons.build_outlined,
                color: const Color(0xFFD97706),
                title: 'Báo hỏng',
                subtitle: 'Gửi phiếu sửa chữa',
                onTap: () => context.push('/maintenance'),
              ),
              _QuickActionTile(
                icon: Icons.forum_outlined,
                color: const Color(0xFF0F766E),
                title: 'Hỏi đáp nội quy',
                subtitle: 'Gõ chữ hoặc giọng nói',
                onTap: () => context.push('/chat'),
              ),
            ],
          ),
          const SizedBox(height: 18),
          const Text(
            'Tiện ích khác',
            style: TextStyle(
              fontSize: 15,
              fontWeight: FontWeight.w700,
              color: Color(0xFF18201D),
            ),
          ),
          const SizedBox(height: 10),
          Card(
            child: ListTile(
              leading: Icon(Icons.person_outline, color: primary),
              title: const Text(
                'Hồ sơ & Đổi mật khẩu',
                style: TextStyle(fontWeight: FontWeight.w600),
              ),
              subtitle: const Text('Xem thông tin tài khoản đang đăng nhập'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/profile'),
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
          if (isLandlord)
            IconButton(
              onPressed: () => context.push('/maintenance'),
              icon: const Icon(Icons.build_outlined),
              tooltip: 'Báo hỏng',
            ),
          if (session.isLoggedIn)
            IconButton(
              onPressed: () => context.push('/profile'),
              icon: const Icon(Icons.person_outline),
              tooltip: 'Hồ sơ',
            ),
          if (session.activeContract || isLandlord)
            NotificationBell(key: ValueKey(session.token)),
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

class _QuickActionTile extends StatelessWidget {
  const _QuickActionTile({
    required this.icon,
    required this.color,
    required this.title,
    required this.subtitle,
    required this.onTap,
  });

  final IconData icon;
  final Color color;
  final String title;
  final String subtitle;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Container(
                padding: const EdgeInsets.all(9),
                decoration: BoxDecoration(
                  color: color.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Icon(icon, color: color, size: 22),
              ),
              Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 14.5,
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                  const SizedBox(height: 2),
                  Text(
                    subtitle,
                    style: const TextStyle(
                      fontSize: 12,
                      color: Color(0xFF5F6D68),
                    ),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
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
