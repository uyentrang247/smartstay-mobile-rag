import 'package:flutter/material.dart';

import '../../../core/services/media_service.dart';
import '../../../core/widgets/image_source_sheet.dart';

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
    final picked = await pickImageFromSheet(context, pickImage);
    if (picked != null) onPicked(picked);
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
