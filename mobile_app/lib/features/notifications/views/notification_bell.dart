import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/network/api_client.dart';
import '../../../core/session/session_store.dart';
import '../repositories/notification_repository.dart';
import '../viewmodels/notification_viewmodel.dart';

class NotificationBell extends StatefulWidget {
  const NotificationBell({super.key});

  @override
  State<NotificationBell> createState() => _NotificationBellState();
}

class _NotificationBellState extends State<NotificationBell> {
  late final repository = NotificationRepository(
    ApiClient(context.read<SessionStore>()),
  );
  late final model = NotificationViewModel(repository);
  late final AppLifecycleListener lifecycle;

  @override
  void initState() {
    super.initState();
    lifecycle = AppLifecycleListener(onResume: model.start, onHide: model.stop);
    model.start();
  }

  @override
  void dispose() {
    lifecycle.dispose();
    model.dispose();
    super.dispose();
  }

  Future<void> openNotifications() async {
    final target = await showModalBottomSheet<String>(
      context: context,
      builder: (_) => _NotificationList(repository: repository),
    );
    if (!mounted) return;
    await model.refresh();
    if (!mounted) return;
    if (target != null) context.push(target);
  }

  @override
  Widget build(BuildContext context) => ChangeNotifierProvider.value(
    value: model,
    child: Builder(
      builder: (context) {
        final count = context.watch<NotificationViewModel>().unread;
        return IconButton(
          tooltip: 'Thông báo',
          onPressed: openNotifications,
          icon: Badge.count(
            count: count,
            isLabelVisible: count > 0,
            child: const Icon(Icons.notifications_outlined),
          ),
        );
      },
    ),
  );
}

class _NotificationList extends StatefulWidget {
  const _NotificationList({required this.repository});

  final NotificationRepository repository;

  @override
  State<_NotificationList> createState() => _NotificationListState();
}

class _NotificationListState extends State<_NotificationList> {
  late var items = widget.repository.list();
  bool opening = false;

  Future<void> openItem(Map<String, dynamic> item) async {
    setState(() => opening = true);
    try {
      if (item['isRead'] != true) {
        await widget.repository.markRead(item['id'] as int);
      }
      if (!mounted) return;
      final id = item['targetId'];
      final route = switch (item['targetType']) {
        'INVOICE' => '/billing/invoices/$id',
        'MAINTENANCE' => '/maintenance/$id',
        _ => null,
      };
      if (route != null) {
        Navigator.of(context).pop(route);
      } else {
        reload();
      }
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Không thể mở thông báo.')),
        );
      }
    } finally {
      if (mounted) setState(() => opening = false);
    }
  }

  @override
  Widget build(BuildContext context) => SafeArea(
    child: FutureBuilder<List<Map<String, dynamic>>>(
      future: items,
      builder: (context, snapshot) {
        if (snapshot.connectionState != ConnectionState.done) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snapshot.hasError) {
          return Center(
            child: TextButton(
              onPressed: reload,
              child: const Text('Không tải được thông báo. Thử lại'),
            ),
          );
        }
        final notifications = snapshot.data ?? [];
        if (notifications.isEmpty) {
          return const Center(child: Text('Chưa có thông báo.'));
        }
        return ListView.builder(
          itemCount: notifications.length,
          itemBuilder: (context, index) {
            final item = notifications[index];
            return ListTile(
              leading: Icon(
                item['isRead'] == true
                    ? Icons.notifications_none
                    : Icons.notifications_active,
              ),
              title: Text(item['title'] as String),
              subtitle: Text(item['message'] as String),
              onTap: opening ? null : () => openItem(item),
            );
          },
        );
      },
    ),
  );

  void reload() {
    setState(() {
      items = widget.repository.list();
    });
  }
}
