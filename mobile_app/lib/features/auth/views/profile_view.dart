import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../viewmodels/auth_viewmodel.dart';

class ProfileView extends StatefulWidget {
  const ProfileView({super.key});
  @override
  State<ProfileView> createState() => _ProfileViewState();
}

class _ProfileViewState extends State<ProfileView> {
  final currentPassword = TextEditingController();
  final newPassword = TextEditingController();
  @override
  void initState() { super.initState(); WidgetsBinding.instance.addPostFrameCallback((_) { if (mounted) context.read<AuthViewModel>().loadProfile(); }); }
  @override
  void dispose() { currentPassword.dispose(); newPassword.dispose(); super.dispose(); }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<AuthViewModel>();
    final profile = model.profile;
    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          icon: const Icon(Icons.arrow_back),
          tooltip: 'Quay lại',
          onPressed: () {
            if (context.canPop()) {
              context.pop();
            } else {
              context.go('/');
            }
          },
        ),
        title: const Text('Hồ sơ'),
      ),
      body: ListView(padding: const EdgeInsets.all(20), children: [
        if (model.isLoading) const LinearProgressIndicator(),
        if (model.errorMessage != null) Text(model.errorMessage!, style: TextStyle(color: Theme.of(context).colorScheme.error)),
        if (profile != null) ...[
          ListTile(title: const Text('Họ tên'), subtitle: Text('${profile['fullName'] ?? ''}')),
          ListTile(title: const Text('Số điện thoại'), subtitle: Text('${profile['phone'] ?? ''}')),
          ListTile(title: const Text('Email'), subtitle: Text('${profile['email'] ?? ''}')),
        ],
        const SizedBox(height: 24),
        Text('Đổi mật khẩu', style: Theme.of(context).textTheme.titleMedium),
        TextField(controller: currentPassword, obscureText: true, decoration: const InputDecoration(labelText: 'Mật khẩu hiện tại')),
        const SizedBox(height: 12),
        TextField(controller: newPassword, obscureText: true, decoration: const InputDecoration(labelText: 'Mật khẩu mới')),
        const SizedBox(height: 12),
        FilledButton(onPressed: model.isLoading ? null : () async {
          final success = await context.read<AuthViewModel>().changePassword(currentPassword.text, newPassword.text);
          if (success && context.mounted) ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Đã đổi mật khẩu')));
        }, child: const Text('Lưu mật khẩu')),
      ]),
    );
  }
}
