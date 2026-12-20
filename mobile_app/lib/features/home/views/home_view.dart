import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:go_router/go_router.dart';
import '../../../core/session/session_store.dart';

class HomeView extends StatelessWidget {
  const HomeView({super.key});
  @override
  Widget build(BuildContext context) {
    final session = context.watch<SessionStore>();
    final title = session.role == 'LANDLORD' ? 'Chủ trọ' : session.activeContract ? 'Khách thuê' : 'Tìm phòng';
    return Scaffold(
      appBar: AppBar(title: Text(title), actions: [
        if (session.isLoggedIn) IconButton(onPressed: () => context.go('/profile'), icon: const Icon(Icons.person_outline), tooltip: 'Hồ sơ'),
        if (session.activeContract || session.role == 'LANDLORD') IconButton(onPressed: null, icon: const Icon(Icons.notifications_outlined), tooltip: 'Thông báo'),
        if (session.isLoggedIn) IconButton(onPressed: () => context.read<SessionStore>().signOut(), icon: const Icon(Icons.logout), tooltip: 'Đăng xuất'),
      ]),
      body: Center(child: Text('Trang chủ $title')),
    );
  }
}
