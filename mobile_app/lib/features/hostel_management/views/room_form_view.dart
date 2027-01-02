import 'dart:io';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:image_picker/image_picker.dart';
import 'package:provider/provider.dart';
import '../../../core/widgets/room_image_widget.dart';
import '../../discovery/models/discovery_models.dart';
import '../models/hostel_management_models.dart';
import '../viewmodels/hostel_management_viewmodel.dart';

class RoomFormView extends StatefulWidget {
  const RoomFormView({super.key, this.editingRoom, this.imagePicker});

  final RoomSummaryModel? editingRoom;
  final ImagePicker? imagePicker;

  @override
  State<RoomFormView> createState() => _RoomFormViewState();
}

class _RoomFormViewState extends State<RoomFormView> {
  final _formKey = GlobalKey<FormState>();
  late final ImagePicker _picker;
  final List<XFile> _pickedImages = [];

  late final TextEditingController _codeCtrl;
  late final TextEditingController _floorCtrl;
  late final TextEditingController _areaCtrl;
  late final TextEditingController _rentCtrl;
  late final TextEditingController _depositCtrl;
  late final TextEditingController _capacityCtrl;
  late final TextEditingController _amenitiesCtrl;

  @override
  void initState() {
    super.initState();
    _picker = widget.imagePicker ?? ImagePicker();
    final r = widget.editingRoom;
    _codeCtrl = TextEditingController(text: r?.code ?? '');
    _floorCtrl = TextEditingController(text: (r?.floor ?? 1).toString());
    _areaCtrl = TextEditingController(text: (r?.area ?? 20).toString());
    _rentCtrl = TextEditingController(text: (r?.rent ?? 2000000).round().toString());
    _depositCtrl = TextEditingController(text: (r?.deposit ?? 2000000).round().toString());
    _capacityCtrl = TextEditingController(text: (r?.capacity ?? 2).toString());
    _amenitiesCtrl = TextEditingController(text: r?.amenities ?? '');
  }

  @override
  void dispose() {
    _codeCtrl.dispose();
    _floorCtrl.dispose();
    _areaCtrl.dispose();
    _rentCtrl.dispose();
    _depositCtrl.dispose();
    _capacityCtrl.dispose();
    _amenitiesCtrl.dispose();
    super.dispose();
  }

  void _showMediaError(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _pickMultiFromGallery() async {
    try {
      final files = await _picker.pickMultiImage(
        imageQuality: 80,
        maxWidth: 1920,
        maxHeight: 1920,
      );
      if (!mounted) return;
      if (files.isNotEmpty) {
        setState(() => _pickedImages.addAll(files));
      }
    } on PlatformException catch (e) {
      final msg = e.code.toLowerCase().contains('denied')
          ? 'Bạn chưa cấp quyền Thư viện ảnh. Vui lòng bật quyền trong Cài đặt.'
          : 'Không thể mở Thư viện ảnh: ${e.message ?? e.code}';
      _showMediaError(msg);
    } catch (_) {
      _showMediaError('Không thể chọn ảnh từ thư viện. Vui lòng thử lại.');
    }
  }

  Future<void> _captureFromCamera() async {
    try {
      final file = await _picker.pickImage(
        source: ImageSource.camera,
        imageQuality: 80,
        maxWidth: 1920,
        maxHeight: 1920,
      );
      if (!mounted) return;
      if (file != null) {
        setState(() => _pickedImages.add(file));
      }
    } on PlatformException catch (e) {
      final msg = e.code.toLowerCase().contains('denied')
          ? 'Bạn chưa cấp quyền Camera. Vui lòng bật quyền trong Cài đặt.'
          : 'Không thể mở Camera: ${e.message ?? e.code}';
      _showMediaError(msg);
    } catch (_) {
      _showMediaError('Không thể chụp ảnh. Vui lòng thử lại.');
    }
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    final vm = context.read<HostelManagementViewModel>();

    final payload = UpsertRoomPayload(
      code: _codeCtrl.text.trim(),
      floor: int.parse(_floorCtrl.text.trim()),
      area: double.parse(_areaCtrl.text.trim()),
      rent: double.parse(_rentCtrl.text.trim()),
      deposit: double.parse(_depositCtrl.text.trim()),
      capacity: int.parse(_capacityCtrl.text.trim()),
      amenities: _amenitiesCtrl.text.trim(),
    );

    final ok = await vm.saveRoom(
      editingRoomId: widget.editingRoom?.id,
      payload: payload,
      newImages: _pickedImages,
    );
    if (!mounted) return;
    if (ok) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(widget.editingRoom == null ? 'Đã thêm phòng mới.' : 'Đã cập nhật phòng.'),
        ),
      );
      Navigator.pop(context);
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.errorMessage ?? 'Lưu phòng thất bại.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<HostelManagementViewModel>();
    final editing = widget.editingRoom;
    final latestRoom = editing == null
        ? null
        : vm.rooms.cast<RoomSummaryModel?>().firstWhere(
              (r) => r?.id == editing.id,
              orElse: () => editing,
            );

    return Scaffold(
      appBar: AppBar(title: Text(editing == null ? 'Thêm phòng mới' : 'Sửa phòng ${editing.code}')),
      body: Form(
        key: _formKey,
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            TextFormField(
              controller: _codeCtrl,
              decoration: const InputDecoration(labelText: 'Mã phòng (VD: P101)'),
              validator: (v) => (v == null || v.trim().isEmpty) ? 'Nhập mã phòng' : null,
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: TextFormField(
                    controller: _floorCtrl,
                    decoration: const InputDecoration(labelText: 'Tầng'),
                    keyboardType: TextInputType.number,
                    validator: (v) => int.tryParse(v ?? '') == null ? 'Số nguyên' : null,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: TextFormField(
                    controller: _areaCtrl,
                    decoration: const InputDecoration(labelText: 'Diện tích (m²)'),
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    validator: (v) => double.tryParse(v ?? '') == null ? 'Nhập số' : null,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: TextFormField(
                    controller: _rentCtrl,
                    decoration: const InputDecoration(labelText: 'Giá thuê (đ)'),
                    keyboardType: TextInputType.number,
                    validator: (v) => double.tryParse(v ?? '') == null ? 'Nhập số' : null,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: TextFormField(
                    controller: _depositCtrl,
                    decoration: const InputDecoration(labelText: 'Tiền cọc (đ)'),
                    keyboardType: TextInputType.number,
                    validator: (v) => double.tryParse(v ?? '') == null ? 'Nhập số' : null,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _capacityCtrl,
              decoration: const InputDecoration(labelText: 'Sức chứa (số người)'),
              keyboardType: TextInputType.number,
              validator: (v) => int.tryParse(v ?? '') == null ? 'Nhập số người' : null,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _amenitiesCtrl,
              decoration: const InputDecoration(labelText: 'Tiện ích (VD: Máy lạnh, Wi-Fi, Gác lửng)'),
              maxLines: 2,
            ),
            const SizedBox(height: 16),

            // Ảnh hiện có trên server
            if (latestRoom != null && latestRoom.images.isNotEmpty) ...[
              const Text('Ảnh hiện có:', style: TextStyle(fontWeight: FontWeight.w600)),
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: latestRoom.images.map((img) {
                  return Stack(
                    children: [
                      RoomImageWidget(
                        imageUrl: img.path,
                        width: 84,
                        height: 84,
                        borderRadius: BorderRadius.circular(8),
                        memCacheWidth: 240,
                        fallbackIcon: Icons.broken_image_outlined,
                        fallbackIconSize: 28,
                      ),
                      Positioned(
                        top: 2,
                        right: 2,
                        child: InkWell(
                          onTap: () => vm.deleteImage(latestRoom.id, img.id),
                          child: const CircleAvatar(
                            radius: 12,
                            backgroundColor: Colors.black54,
                            child: Icon(Icons.close, size: 14, color: Colors.white),
                          ),
                        ),
                      ),
                    ],
                  );
                }).toList(),
              ),
              const SizedBox(height: 12),
            ],

            // Chọn / chụp nhiều ảnh mới
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: _pickMultiFromGallery,
                    icon: const Icon(Icons.photo_library_outlined),
                    label: const Text(
                      'Chọn nhiều ảnh',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: _captureFromCamera,
                    icon: const Icon(Icons.camera_alt_outlined),
                    label: const Text(
                      'Chụp ảnh',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ),
              ],
            ),
            if (_pickedImages.isNotEmpty) ...[
              const SizedBox(height: 10),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: _pickedImages.asMap().entries.map((entry) {
                  return Stack(
                    children: [
                      ClipRRect(
                        borderRadius: BorderRadius.circular(8),
                        child: Image.file(
                          File(entry.value.path),
                          width: 84,
                          height: 84,
                          fit: BoxFit.cover,
                        ),
                      ),
                      Positioned(
                        top: 2,
                        right: 2,
                        child: InkWell(
                          onTap: () => setState(() => _pickedImages.removeAt(entry.key)),
                          child: const CircleAvatar(
                            radius: 12,
                            backgroundColor: Colors.black54,
                            child: Icon(Icons.close, size: 14, color: Colors.white),
                          ),
                        ),
                      ),
                    ],
                  );
                }).toList(),
              ),
            ],

            const SizedBox(height: 24),
            FilledButton(
              onPressed: vm.isSaving ? null : _submit,
              child: vm.isSaving
                  ? const SizedBox(
                      width: 20,
                      height: 20,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : Text(editing == null ? 'Thêm phòng' : 'Lưu phòng'),
            ),
          ],
        ),
      ),
    );
  }
}
