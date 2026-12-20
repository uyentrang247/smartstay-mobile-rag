import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../../../core/services/media_service.dart';

/// Ô chụp hoặc chọn một mặt CCCD, có xem trước ảnh.
class CitizenImagePicker extends StatelessWidget {
  const CitizenImagePicker({
    super.key,
    required this.label,
    required this.image,
    required this.pickImage,
    required this.onPicked,
  });
  final String label;
  final PickedImage? image;
  final Future<PickedImage?> Function({required bool fromCamera}) pickImage;
  final ValueChanged<PickedImage> onPicked;

  Future<void> _choose(BuildContext context) async {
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
    if (fromCamera == null) return;
    try {
      final picked = await pickImage(fromCamera: fromCamera);
      if (picked != null) onPicked(picked);
    } on PlatformException {
      // Từ chối quyền hoặc máy không có camera: báo cho người dùng, không làm crash app.
      messenger.showSnackBar(
        const SnackBar(content: Text('Không mở được camera hoặc thư viện ảnh. Hãy kiểm tra quyền của ứng dụng.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    final picked = image;
    return Semantics(
      button: true,
      label: picked == null ? 'Chụp $label' : 'Đổi ảnh $label',
      child: InkWell(
        onTap: () => _choose(context),
        borderRadius: BorderRadius.circular(10),
        child: Ink(
          height: 110,
          decoration: BoxDecoration(
            color: Colors.white,
            borderRadius: BorderRadius.circular(10),
            border: Border.all(color: colors.outlineVariant),
            image: picked == null ? null : DecorationImage(image: MemoryImage(picked.bytes), fit: BoxFit.cover),
          ),
          child: picked != null
              ? null
              : Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Icon(Icons.add_a_photo_outlined, color: colors.primary),
                    const SizedBox(height: 8),
                    Text(label, textAlign: TextAlign.center),
                  ],
                ),
        ),
      ),
    );
  }
}
