import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:rental_management_app/core/widgets/empty_state_view.dart';
import 'package:rental_management_app/core/widgets/error_retry_view.dart';
import 'package:rental_management_app/core/widgets/loading_view.dart';
import 'package:rental_management_app/core/widgets/zoomable_image_viewer.dart';

const List<int> _kSamplePng = <int>[
  0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
  0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
  0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00,
  0x0A, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
  0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49,
  0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
];

void main() {
  testWidgets('LoadingView hiển thị indicator và thông báo', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(home: Scaffold(body: LoadingView(message: 'Đang tải...'))),
    );
    expect(find.byType(CircularProgressIndicator), findsOneWidget);
    expect(find.text('Đang tải...'), findsOneWidget);
  });

  testWidgets('ErrorRetryView gọi callback khi bấm Thử lại', (tester) async {
    var retried = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ErrorRetryView(
            message: 'Mất kết nối máy chủ',
            onRetry: () => retried = true,
          ),
        ),
      ),
    );

    expect(find.text('Mất kết nối máy chủ'), findsOneWidget);
    await tester.tap(find.text('Thử lại'));
    await tester.pump();
    expect(retried, isTrue);
  });

  testWidgets('EmptyStateView hiển thị tiêu đề, mô tả và nút hành động', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: EmptyStateView(
            title: 'Chưa có hóa đơn',
            message: 'Chưa có hóa đơn nào trong tháng này.',
            action: FilledButton(onPressed: () {}, child: const Text('Xuất hóa đơn')),
          ),
        ),
      ),
    );
    expect(find.text('Chưa có hóa đơn'), findsOneWidget);
    expect(find.text('Chưa có hóa đơn nào trong tháng này.'), findsOneWidget);
    expect(find.text('Xuất hóa đơn'), findsOneWidget);
  });

  testWidgets('ZoomableImageViewer hiển thị ảnh trong InteractiveViewer', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: ZoomableImageViewer(
          title: 'Ảnh phòng',
          imageProvider: MemoryImage(Uint8List.fromList(_kSamplePng)),
        ),
      ),
    );
    expect(find.text('Ảnh phòng'), findsOneWidget);
    expect(find.byType(InteractiveViewer), findsOneWidget);
  });
}