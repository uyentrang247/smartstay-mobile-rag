import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../services/media_service.dart';

/// Hỏi chụp ảnh hay chọn từ thư viện. Trả về null khi người dùng hủy hoặc không cấp quyền.
Future<PickedImage?> pickImageFromSheet(
  BuildContext context,
  Future<PickedImage?> Function({required bool fromCamera}) pickImage,
) async {
  final messenger = ScaffoldMessenger.of(context);
  final fromCamera = await showModalBottomSheet<bool>(
    context: context,
    builder: (context) => SafeArea(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          ListTile(
            leading: const Icon(Icons.photo_camera_outlined),
            title: const Text('Chụp ảnh'),
            onTap: () => Navigator.pop(context, true),
          ),
          ListTile(
            leading: const Icon(Icons.photo_library_outlined),
            title: const Text('Chọn từ thư viện'),
            onTap: () => Navigator.pop(context, false),
          ),
        ],
      ),
    ),
  );
  if (fromCamera == null) return null;
  try {
    return await pickImage(fromCamera: fromCamera);
  } on PlatformException {
    // Từ chối quyền hoặc máy không có camera: báo cho người dùng, không làm crash app.
    messenger.showSnackBar(
      const SnackBar(content: Text('Không mở được camera hoặc thư viện ảnh. Hãy kiểm tra quyền của ứng dụng.')),
    );
    return null;
  }
}
