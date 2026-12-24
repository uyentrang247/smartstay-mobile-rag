import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../../../core/services/qr_saver_service.dart';
import '../models/billing_models.dart';

class VietQrCard extends StatefulWidget {
  const VietQrCard({
    super.key,
    required this.vietQr,
    required this.invoiceCode,
    required this.isPaid,
    this.qrSaver,
  });

  final VietQrInfo vietQr;
  final String invoiceCode;
  final bool isPaid;
  final QrSaverService? qrSaver;

  @override
  State<VietQrCard> createState() => _VietQrCardState();
}

class _VietQrCardState extends State<VietQrCard> {
  final GlobalKey _qrBoundaryKey = GlobalKey();
  late final QrSaverService _saver = widget.qrSaver ?? PlatformQrSaverService();
  bool _busy = false;

  Future<void> _copyText(String value, String label) async {
    await Clipboard.setData(ClipboardData(text: value));
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text('Đã sao chép $label: $value')),
    );
  }

  Future<void> _saveQr() async {
    if (_busy) return;
    setState(() => _busy = true);
    try {
      final bytes = await captureBoundaryAsPng(_qrBoundaryKey);
      if (bytes == null) {
        throw Exception('Không tạo được ảnh QR. Vui lòng thử lại.');
      }
      await _saver.saveToGallery(
        bytes,
        fileName: 'VietQR_${widget.invoiceCode}',
      );
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đã lưu ảnh mã VietQR vào thư viện ảnh.')),
      );
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(e.toString().replaceFirst('Exception: ', '')),
        ),
      );
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _shareQr() async {
    if (_busy) return;
    setState(() => _busy = true);
    try {
      final bytes = await captureBoundaryAsPng(_qrBoundaryKey);
      if (bytes == null) {
        throw Exception('Không tạo được ảnh QR để chia sẻ.');
      }
      final qr = widget.vietQr;
      await _saver.shareImage(
        bytes,
        fileName: 'VietQR_${widget.invoiceCode}',
        text:
            'Thanh toán hóa đơn ${widget.invoiceCode}\n'
            'Ngân hàng: ${qr.bankName}\n'
            'STK: ${qr.accountNumber} (${qr.accountName})\n'
            'Số tiền: ${formatVnd(qr.amount)}\n'
            'Nội dung: ${qr.transferContent}',
      );
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(e.toString().replaceFirst('Exception: ', '')),
        ),
      );
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final qr = widget.vietQr;
    if (!qr.isConfigured || qr.qrPayload.isEmpty) {
      return Card(
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            children: [
              const Icon(Icons.info_outline, color: Colors.orange),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  'Chủ trọ chưa cấu hình tài khoản ngân hàng nhận VietQR. Vui lòng liên hệ chủ trọ để thanh toán.',
                  style: Theme.of(context).textTheme.bodyMedium,
                ),
              ),
            ],
          ),
        ),
      );
    }

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            RepaintBoundary(
              key: _qrBoundaryKey,
              child: Container(
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: const Color(0xFFDCE8E4)),
                ),
                child: Column(
                  children: [
                    Text(
                      widget.isPaid
                          ? 'Mã VietQR (Đã thanh toán)'
                          : 'Quét mã VietQR để thanh toán',
                      style: Theme.of(context).textTheme.titleMedium?.copyWith(
                            fontWeight: FontWeight.bold,
                            color: const Color(0xFF087766),
                          ),
                    ),
                    const SizedBox(height: 12),
                    QrImageView(
                      data: qr.qrPayload,
                      version: QrVersions.auto,
                      size: 210,
                      backgroundColor: Colors.white,
                    ),
                    const SizedBox(height: 12),
                    Text(
                      qr.bankName,
                      style: const TextStyle(
                        fontWeight: FontWeight.bold,
                        fontSize: 15,
                      ),
                    ),
                    Text(
                      'STK: ${qr.accountNumber}',
                      style: const TextStyle(fontSize: 15),
                    ),
                    Text(
                      qr.accountName,
                      style: TextStyle(color: Colors.grey.shade700),
                    ),
                    const SizedBox(height: 6),
                    Text(
                      formatVnd(qr.amount),
                      style: const TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.bold,
                        color: Color(0xFF087766),
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      'Nội dung CK: ${qr.transferContent}',
                      style: const TextStyle(fontWeight: FontWeight.w600),
                    ),
                  ],
                ),
              ),
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: () => _copyText(qr.accountNumber, 'STK'),
                    icon: const Icon(Icons.copy_outlined, size: 18),
                    label: const Text('Copy STK'),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: () =>
                        _copyText(qr.transferContent, 'nội dung CK'),
                    icon: const Icon(Icons.content_copy_outlined, size: 18),
                    label: const Text('Copy nội dung'),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 8),
            Row(
              children: [
                Expanded(
                  child: FilledButton.tonalIcon(
                    onPressed: _busy ? null : _saveQr,
                    icon: const Icon(Icons.download_outlined, size: 18),
                    label: Text(_busy ? 'Đang xử lý...' : 'Lưu ảnh QR'),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: FilledButton.tonalIcon(
                    onPressed: _busy ? null : _shareQr,
                    icon: const Icon(Icons.share_outlined, size: 18),
                    label: const Text('Chia sẻ QR'),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}