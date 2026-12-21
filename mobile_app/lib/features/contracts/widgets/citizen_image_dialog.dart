import 'dart:typed_data';

import 'package:flutter/material.dart';

/// Tải ảnh CCCD qua API có JWT rồi cho phóng to. Ảnh chỉ nằm trong bộ nhớ, không lưu xuống máy.
Future<void> showCitizenImage(BuildContext context, {required String title, required Future<Uint8List> image}) {
  return showDialog<void>(
    context: context,
    builder: (context) => AlertDialog(
      title: Text(title),
      content: SizedBox(
        width: 400,
        height: 280,
        child: FutureBuilder<Uint8List>(
          future: image,
          builder: (context, snapshot) {
            if (snapshot.hasError) return Center(child: Text('${snapshot.error}', textAlign: TextAlign.center));
            if (!snapshot.hasData) return const Center(child: CircularProgressIndicator());
            return InteractiveViewer(
              maxScale: 5,
              child: Image.memory(
                snapshot.data!,
                fit: BoxFit.contain,
                errorBuilder: (_, _, _) => const Center(child: Text('Không hiển thị được ảnh.')),
              ),
            );
          },
        ),
      ),
      actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text('Đóng'))],
    ),
  );
}
