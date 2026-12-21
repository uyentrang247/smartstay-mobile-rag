import 'dart:typed_data';

import 'package:image_picker/image_picker.dart';

class PickedImage {
  const PickedImage({required this.name, required this.bytes});
  final String name;
  final Uint8List bytes;
}

/// Bọc camera và thư viện ảnh để ViewModel không phụ thuộc trực tiếp vào plugin.
class MediaService {
  MediaService({ImagePicker? picker}) : _picker = picker ?? ImagePicker();
  final ImagePicker _picker;

  /// Trả về null khi người dùng bấm hủy. Ảnh được thu nhỏ để luôn dưới giới hạn 5MB của Backend.
  Future<PickedImage?> pickImage({required bool fromCamera}) async {
    final file = await _picker.pickImage(
      source: fromCamera ? ImageSource.camera : ImageSource.gallery,
      maxWidth: 1600,
      maxHeight: 1600,
      imageQuality: 85,
    );
    if (file == null) return null;
    return PickedImage(name: file.name, bytes: await file.readAsBytes());
  }
}
