import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class SessionStore extends ChangeNotifier {
  SessionStore({FlutterSecureStorage? storage})
      : _storage = storage ?? const FlutterSecureStorage();

  final FlutterSecureStorage _storage;
  String? token;
  String? role;
  bool activeContract = false;
  bool ready = false;

  bool get isLoggedIn => token != null && token!.isNotEmpty;

  Future<void> restore() async {
    token = await _storage.read(key: 'token');
    role = await _storage.read(key: 'role');
    activeContract = await _storage.read(key: 'activeContract') == 'true';
    ready = true;
    notifyListeners();
  }

  Future<void> signIn(String newToken, String newRole, bool hasActiveContract) async {
    await _storage.write(key: 'token', value: newToken);
    await _storage.write(key: 'role', value: newRole);
    await _storage.write(key: 'activeContract', value: hasActiveContract.toString());
    token = newToken;
    role = newRole;
    activeContract = hasActiveContract;
    notifyListeners();
  }

  Future<void> signOut() async {
    await _storage.delete(key: 'token');
    await _storage.delete(key: 'role');
    await _storage.delete(key: 'activeContract');
    token = null;
    role = null;
    activeContract = false;
    notifyListeners();
  }
}
