import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/widgets/image_source_sheet.dart';
import '../models/maintenance.dart';
import '../viewmodels/create_maintenance_viewmodel.dart';

class CreateMaintenanceView extends StatefulWidget {
  const CreateMaintenanceView({super.key});
  @override
  State<CreateMaintenanceView> createState() => _CreateMaintenanceViewState();
}

class _CreateMaintenanceViewState extends State<CreateMaintenanceView> {
  final _form = GlobalKey<FormState>();
  final _description = TextEditingController();
  String? _category;

  @override
  void dispose() {
    _description.dispose();
    super.dispose();
  }

  Future<void> _addImage() async {
    final model = context.read<CreateMaintenanceViewModel>();
    final image = await pickImageFromSheet(context, model.pickImage);
    if (image != null) model.addImage(image);
  }

  Future<void> _submit() async {
    FocusScope.of(context).unfocus();
    if (!_form.currentState!.validate()) return;
    final messenger = ScaffoldMessenger.of(context);
    final sent = await context.read<CreateMaintenanceViewModel>().submit(
      category: _category!,
      description: _description.text,
    );
    if (!sent || !mounted) return;
    messenger.showSnackBar(const SnackBar(content: Text('Đã gửi báo hỏng cho chủ trọ.')));
    context.pop();
  }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<CreateMaintenanceViewModel>();
    return Scaffold(
      appBar: AppBar(title: const Text('Gửi báo hỏng')),
      body: Form(
        key: _form,
        // Không dùng ListView: ô bị cuộn khuất sẽ bị gỡ ra và Form không kiểm tra được.
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              DropdownButtonFormField<String>(
                autovalidateMode: AutovalidateMode.onUserInteraction,
                initialValue: _category,
                decoration: const InputDecoration(labelText: 'Loại hỏng hóc'),
                items: [
                  for (final entry in maintenanceCategories.entries)
                    DropdownMenuItem(value: entry.key, child: Text(entry.value)),
                ],
                onChanged: (value) => _category = value,
                validator: (value) => value == null ? 'Vui lòng chọn loại hỏng hóc.' : null,
              ),
              const SizedBox(height: 16),
              TextFormField(
                controller: _description,
                autovalidateMode: AutovalidateMode.onUserInteraction,
                minLines: 3,
                maxLines: 6,
                maxLength: 1000,
                textCapitalization: TextCapitalization.sentences,
                decoration: const InputDecoration(labelText: 'Mô tả', alignLabelWithHint: true),
                validator: validateDescription,
              ),
              const SizedBox(height: 16),
              Text(
                'Ảnh (${model.images.length}/$maxMaintenanceImages, không bắt buộc)',
                style: Theme.of(context).textTheme.titleMedium,
              ),
              const SizedBox(height: 8),
              Wrap(
                spacing: 12,
                runSpacing: 12,
                children: [
                  for (final (index, image) in model.images.indexed)
                    Stack(
                      children: [
                        ClipRRect(
                          borderRadius: BorderRadius.circular(10),
                          child: Image.memory(image.bytes, width: 96, height: 96, fit: BoxFit.cover),
                        ),
                        Positioned(
                          top: 0,
                          right: 0,
                          child: IconButton.filled(
                            tooltip: 'Xóa ảnh ${index + 1}',
                            iconSize: 18,
                            visualDensity: VisualDensity.compact,
                            onPressed: model.isSaving ? null : () => model.removeImage(index),
                            icon: const Icon(Icons.close),
                          ),
                        ),
                      ],
                    ),
                  if (model.canAddImage)
                    SizedBox(
                      width: 96,
                      height: 96,
                      child: OutlinedButton(
                        onPressed: model.isSaving ? null : _addImage,
                        style: OutlinedButton.styleFrom(
                          padding: EdgeInsets.zero,
                          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                        ),
                        child: const Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [Icon(Icons.add_a_photo_outlined), SizedBox(height: 4), Text('Thêm ảnh')],
                        ),
                      ),
                    ),
                ],
              ),
              if (model.submitError != null)
                Padding(
                  padding: const EdgeInsets.only(top: 16),
                  child: Text(
                    model.submitError!,
                    style: TextStyle(color: Theme.of(context).colorScheme.error),
                  ),
                ),
              const SizedBox(height: 24),
              FilledButton(
                onPressed: model.isSaving ? null : _submit,
                child: Text(model.isSaving ? 'Đang gửi...' : 'Gửi cho chủ trọ'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
