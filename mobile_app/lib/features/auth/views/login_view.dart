import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../viewmodels/auth_viewmodel.dart';

class LoginView extends StatefulWidget {
  const LoginView({super.key});
  @override
  State<LoginView> createState() => _LoginViewState();
}

class _LoginViewState extends State<LoginView> {
  final identifier = TextEditingController();
  final password = TextEditingController();
  @override
  void dispose() { identifier.dispose(); password.dispose(); super.dispose(); }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<AuthViewModel>();
    return Scaffold(
      appBar: AppBar(title: const Text('Đăng nhập')),
      body: Center(child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 420),
        child: Padding(padding: const EdgeInsets.all(24), child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(controller: identifier, decoration: const InputDecoration(labelText: 'Số điện thoại hoặc email')),
            const SizedBox(height: 12),
            TextField(controller: password, obscureText: true, decoration: const InputDecoration(labelText: 'Mật khẩu')),
            if (model.errorMessage != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(model.errorMessage!, style: TextStyle(color: Theme.of(context).colorScheme.error))),
            const SizedBox(height: 20),
            FilledButton(onPressed: model.isLoading ? null : () => context.read<AuthViewModel>().login(identifier.text, password.text), child: Text(model.isLoading ? 'Đang đăng nhập...' : 'Đăng nhập')),
          ],
        )),
      )),
    );
  }
}
