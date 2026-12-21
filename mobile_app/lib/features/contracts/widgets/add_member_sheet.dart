import 'package:flutter/material.dart';

import '../../../core/services/media_service.dart';
import '../models/contract_rules.dart';
import '../viewmodels/contract_detail_viewmodel.dart';
import 'citizen_image_picker.dart';

/// Trả về true khi đã thêm thành công.
Future<bool?> showAddMemberSheet(BuildContext context, ContractDetailViewModel model) => showModalBottomSheet<bool>(
  context: context,
  isScrollControlled: true,
  useSafeArea: true,
  builder: (_) => _AddMemberSheet(model: model),
);

class _AddMemberSheet extends StatefulWidget {
  const _AddMemberSheet({required this.model});
  final ContractDetailViewModel model;
  @override
  State<_AddMemberSheet> createState() => _AddMemberSheetState();
}

class _AddMemberSheetState extends State<_AddMemberSheet> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _citizenId = TextEditingController();
  final _phone = TextEditingController();
  PickedImage? _front;
  PickedImage? _back;
  String? _error;

  @override
  void dispose() {
    _name.dispose();
    _citizenId.dispose();
    _phone.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!_form.currentState!.validate()) return;
    setState(() => _error = null);
    final added = await widget.model.addMember(
      fullName: _name.text,
      citizenId: _citizenId.text,
      phone: _phone.text,
      front: _front,
      back: _back,
    );
    if (!mounted) return;
    if (added) {
      Navigator.pop(context, true);
    } else {
      setState(() => _error = widget.model.actionError);
    }
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.model,
      builder: (context, _) => SingleChildScrollView(
        padding: EdgeInsets.fromLTRB(20, 20, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
        child: Form(
          key: _form,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            mainAxisSize: MainAxisSize.min,
            children: [
              Text('Thêm người ở ghép', style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 16),
              TextFormField(
                controller: _name,
                textCapitalization: TextCapitalization.words,
                decoration: const InputDecoration(labelText: 'Họ tên'),
                validator: validateName,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _citizenId,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(labelText: 'Số CCCD (12 số)'),
                validator: validateCitizenId,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _phone,
                keyboardType: TextInputType.phone,
                decoration: const InputDecoration(labelText: 'Số điện thoại (không bắt buộc)'),
                validator: validateOptionalPhone,
              ),
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(
                    child: CitizenImagePicker(
                      label: 'CCCD mặt trước',
                      image: _front,
                      pickImage: widget.model.pickImage,
                      onPicked: (image) => setState(() => _front = image),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: CitizenImagePicker(
                      label: 'CCCD mặt sau',
                      image: _back,
                      pickImage: widget.model.pickImage,
                      onPicked: (image) => setState(() => _back = image),
                    ),
                  ),
                ],
              ),
              if (_error != null)
                Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Text(_error!, style: TextStyle(color: Theme.of(context).colorScheme.error)),
                ),
              const SizedBox(height: 16),
              FilledButton(
                onPressed: widget.model.isSaving ? null : _submit,
                child: Text(widget.model.isSaving ? 'Đang lưu...' : 'Thêm người ở'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
