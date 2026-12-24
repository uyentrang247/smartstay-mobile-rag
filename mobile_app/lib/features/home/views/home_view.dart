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
    if (isLandlord) {
      final existing =
          Provider.of<HostelManagementViewModel?>(context, listen: false);
      final roomView = existing != null
          ? const RoomManagementView()
          : ChangeNotifierProvider(
              create: (ctx) => HostelManagementViewModel(
                HostelManagementRepository(
                  ApiClient(ctx.read<SessionStore>()),
                ),
              ),
              child: const RoomManagementView(),
            );
      body = Column(
        children: [
          _LandlordQuickBar(
            onContracts: () => context.push('/contracts'),
            onMeters: () => context.push('/billing/meters'),
            onInvoices: () => context.push('/billing/invoices'),
            onKnowledge: () => context.push('/knowledge'),
          ),
          Expanded(child: roomView),
        ],
      );
    } else if (isTenantWithContract) {
      body = ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Card(
            child: ListTile(
              leading: const Icon(Icons.description_outlined, color: Color(0xFF087766)),
              title: const Text('Hợp đồng của tôi'),
              subtitle: const Text('Xem chi tiết phòng thuê và người ở ghép'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/contracts'),
            ),
          ),
          const SizedBox(height: 8),
          Card(
            child: ListTile(
              leading: const Icon(Icons.receipt_long_outlined, color: Color(0xFF087766)),
              title: const Text('Hóa đơn & VietQR'),
              subtitle: const Text('Xem tiền điện nước hàng tháng và mã QR thanh toán'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/billing/invoices'),
            ),
          ),
          const SizedBox(height: 8),
          Card(
            child: ListTile(
              leading: const Icon(Icons.forum_outlined, color: Color(0xFF087766)),
              title: const Text('Trợ lý AI nội quy'),
              subtitle: const Text('Hỏi đáp nội quy khu trọ bằng chữ hoặc giọng nói'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => context.push('/chat'),
            ),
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

class _LandlordQuickBar extends StatelessWidget {
  const _LandlordQuickBar({
    required this.onContracts,
    required this.onMeters,
    required this.onInvoices,
    required this.onKnowledge,
  });

  final VoidCallback onContracts;
  final VoidCallback onMeters;
  final VoidCallback onInvoices;
  final VoidCallback onKnowledge;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      color: Colors.white,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(
          children: [
            ActionChip(
              avatar: const Icon(Icons.electric_meter_outlined, size: 18),
              label: const Text('Ghi điện nước'),
              onPressed: onMeters,
            ),
            const SizedBox(width: 8),
            ActionChip(
              avatar: const Icon(Icons.receipt_long_outlined, size: 18),
              label: const Text('Hóa đơn'),
              onPressed: onInvoices,
            ),
            const SizedBox(width: 8),
            ActionChip(
              avatar: const Icon(Icons.description_outlined, size: 18),
              label: const Text('Hợp đồng'),
              onPressed: onContracts,
            ),
            const SizedBox(width: 8),
            ActionChip(
              avatar: const Icon(Icons.menu_book_outlined, size: 18),
              label: const Text('Kho nội quy AI'),
              onPressed: onKnowledge,
            ),
          ],
        ),
      ),
    );
  }
}