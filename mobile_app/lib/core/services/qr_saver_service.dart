import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:flutter/widgets.dart';
import 'package:gal/gal.dart';
import 'package:share_plus/share_plus.dart';

/// Giao diện lưu & chia sẻ ảnh QR (tách riêng để dễ giả lập khi viết Widget test).
abstract class QrSaverService {
  Future<void> saveToGallery(Uint8List pngBytes, {required String fileName});

  Future<void> shareImage(
    Uint8List pngBytes, {
    required String fileName,
    String? text,
  });
}

class PlatformQrSaverService implements QrSaverService {
  @override
  Future<void> saveToGallery(
    Uint8List pngBytes, {
    required String fileName,
  }) async {
    try {
      await Gal.putImageBytes(pngBytes, name: fileName);
    } on GalException catch (e) {
      if (e.type.name == 'accessDenied') {
        throw Exception(
          'Bạn chưa cấp quyền lưu ảnh vào thư viện. Vui lòng bật quyền trong Cài đặt ứng dụng.',
        );
      }
      throw Exception('Không thể lưu ảnh QR vào thư viện (${e.type.message}).');
    }
  }

  @override
  Future<void> shareImage(
    Uint8List pngBytes, {
    required String fileName,
    String? text,
  }) async {
    final file = XFile.fromData(
      pngBytes,
      mimeType: 'image/png',
      name: '$fileName.png',
    );
    await SharePlus.instance.share(
      ShareParams(
        files: [file],
        text: text,
      ),
    );
  }
}

/// Chụp RepaintBoundary chứa thẻ VietQR thành ảnh PNG sắc nét.
Future<Uint8List?> captureBoundaryAsPng(GlobalKey boundaryKey) async {
  final boundary = boundaryKey.currentContext?.findRenderObject()
      as RenderRepaintBoundary?;
  if (boundary == null) return null;

  final image = await boundary.toImage(pixelRatio: 3.0);
  final byteData = await image.toByteData(format: ui.ImageByteFormat.png);
  return byteData?.buffer.asUint8List();
}