import 'package:flutter/material.dart';

class ZoomableImageViewer extends StatelessWidget {
  const ZoomableImageViewer({
    super.key,
    required this.imageProvider,
    this.title = 'Xem ảnh',
    this.minScale = 1.0,
    this.maxScale = 4.0,
  });

  final ImageProvider imageProvider;
  final String title;
  final double minScale;
  final double maxScale;

  static Future<void> show(
    BuildContext context, {
    required ImageProvider imageProvider,
    String title = 'Xem ảnh',
  }) {
    return Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => ZoomableImageViewer(
          imageProvider: imageProvider,
          title: title,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text(title),
      ),
      body: Center(
        child: InteractiveViewer(
          minScale: minScale,
          maxScale: maxScale,
          child: Image(
            image: imageProvider,
            fit: BoxFit.contain,
            errorBuilder: (_, _, _) => const Padding(
              padding: EdgeInsets.all(24),
              child: Text(
                'Không hiển thị được ảnh.',
                style: TextStyle(color: Colors.white),
              ),
            ),
          ),
        ),
      ),
    );
  }
}