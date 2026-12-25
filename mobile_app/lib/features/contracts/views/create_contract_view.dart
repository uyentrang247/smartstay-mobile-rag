import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../../core/widgets/error_retry_view.dart';
import '../models/contract.dart';
import '../models/contract_rules.dart';
import '../viewmodels/create_contract_viewmodel.dart';
import '../widgets/citizen_image_picker.dart';

class CreateContractView extends StatefulWidget {
  const CreateContractView({super.key});
  @override
  State<CreateContractView> createState() => _CreateContractViewState();
}

class _CreateContractViewState extends State<CreateContractView> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _phone = TextEditingController();
  final _email = TextEditingController();
  final _citizenId = TextEditingController();
  final _duration = TextEditingController(text: '6');
  final _rent = TextEditingController();
  final _deposit = TextEditingController();
  final _electricity = TextEditingController(text: '0');
  final _water = TextEditingController(text: '0');

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<CreateContractViewModel>().loadRooms();
    });
  }

  @override
  void dispose() {
    final controllers = [_name, _phone, _email, _citizenId, _duration, _rent, _deposit, _electricity, _water];
    for (final controller in controllers) {
      controller.dispose();
    }
    super.dispose();
  }

  void _selectRoom(AvailableRoom? room) {
    context.read<CreateContractViewModel>().selectRoom(room);
    if (room == null) return;
    // Điền sẵn giá của phòng, chủ trọ vẫn sửa được.
    _rent.text = room.rent.round().toString();
    _deposit.text = room.deposit.round().toString();
  }

  Future<void> _pickDate() async {
    final model = context.read<CreateContractViewModel>();
    final now = DateTime.now();
    final date = await showDatePicker(
      context: context,
      initialDate: model.startDate,
      firstDate: DateTime(now.year - 1, now.month, now.day),
      lastDate: DateTime(now.year + 1, now.month, now.day),
    );
    if (date != null) model.changeStartDate(date);
  }

  Future<void> _submit() async {
    FocusScope.of(context).unfocus();
    if (!_form.currentState!.validate()) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Vui lòng kiểm tra lại các ô báo đỏ.')),
      );
      return;
    }
    final result = await context.read<CreateContractViewModel>().submit(
      fullName: _name.text,
      phone: _phone.text,
      email: _email.text,
      citizenId: _citizenId.text,
      durationMonths: int.parse(_duration.text.trim()),
      rent: int.parse(_rent.text.trim()),
      deposit: int.parse(_deposit.text.trim()),
      initialElectricity: int.parse(_electricity.text.trim()),
      initialWater: int.parse(_water.text.trim()),
    );
    if (result == null || !mounted) return;
    await _showSuccess(result);
    if (mounted) context.pop();
  }

  Future<void> _showSuccess(CreateContractResult result) {
    final password = result.temporaryPassword;
    return showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (context) => AlertDialog(
        title: const Text('Đã tạo hợp đồng'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(switch ((result.isNewAccount, result.emailSent)) {
              (true, true) => 'Tài khoản mới đã được gửi qua email cho khách.',
              (true, false) =>
                'Chưa gửi được email. Hãy đưa trực tiếp tài khoản này cho khách, mật khẩu chỉ hiện một lần:',
              (false, _) => 'Khách dùng lại tài khoản cũ để đăng nhập.',
            }),
            const SizedBox(height: 12),
            SelectableText('Tài khoản: ${result.loginPhone}'),
            if (password != null) SelectableText('Mật khẩu tạm: $password'),
          ],
        ),
        actions: [FilledButton(onPressed: () => Navigator.pop(context), child: const Text('Xong'))],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final model = context.watch<CreateContractViewModel>();
    return Scaffold(
      appBar: AppBar(title: const Text('Tạo hợp đồng')),
      body: model.errorMessage != null
          ? ErrorRetryView(message: model.errorMessage!, onRetry: model.loadRooms)
          : model.isLoading
          ? const Center(child: CircularProgressIndicator())
          : model.rooms.isEmpty
          ? const Center(child: Text('Không còn phòng trống để tạo hợp đồng.'))
          : _buildForm(model),
    );
  }

  Widget _buildForm(CreateContractViewModel model) => Form(
    key: _form,
    child: SingleChildScrollView(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _title('Phòng'),
          DropdownButtonFormField<AvailableRoom>(
            initialValue: model.selectedRoom,
            isExpanded: true,
            decoration: const InputDecoration(labelText: 'Phòng trống'),
            items: [
              for (final room in model.rooms)
                DropdownMenuItem(value: room, child: Text('Phòng ${room.code} · tối đa ${room.capacity} người')),
            ],
            onChanged: _selectRoom,
            validator: (value) => value == null ? 'Vui lòng chọn phòng.' : null,
          ),
          _title('Khách thuê'),
          _field(_name, 'Họ tên', validateName, keyboard: TextInputType.name),
          _field(_phone, 'Số điện thoại', validatePhone, keyboard: TextInputType.phone),
          _field(_email, 'Email', validateEmail, keyboard: TextInputType.emailAddress),
          _field(_citizenId, 'Số CCCD (12 số)', validateCitizenId),
          Row(
            children: [
              Expanded(
                child: CitizenImagePicker(
                  label: 'CCCD mặt trước',
                  image: model.front,
                  pickImage: model.pickImage,
                  onPicked: (image) => model.setImage(image, isFront: true),
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: CitizenImagePicker(
                  label: 'CCCD mặt sau',
                  image: model.back,
                  pickImage: model.pickImage,
                  onPicked: (image) => model.setImage(image, isFront: false),
                ),
              ),
            ],
          ),
          _title('Điều khoản'),
          ListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('Ngày bắt đầu'),
            subtitle: Text(formatDate(model.startDate)),
            trailing: const Icon(Icons.calendar_today_outlined),
            onTap: _pickDate,
          ),
          _field(_duration, 'Thời hạn (tháng)', validateDuration),
          _field(_rent, 'Giá thuê mỗi tháng (đ)', validateRent),
          _field(_deposit, 'Tiền cọc (đ)', validateNonNegative),
          _field(_electricity, 'Chỉ số điện ban đầu (kWh)', validateNonNegative),
          _field(_water, 'Chỉ số nước ban đầu (m³)', validateNonNegative),
          if (model.submitError != null)
            Padding(
              padding: const EdgeInsets.only(bottom: 12),
              child: Text(model.submitError!, style: TextStyle(color: Theme.of(context).colorScheme.error)),
            ),
          FilledButton(
            onPressed: model.isSaving ? null : _submit,
            child: Text(model.isSaving ? 'Đang tạo...' : 'Tạo hợp đồng'),
          ),
        ],
      ),
    ),
  );

  Widget _title(String text) => Padding(
    padding: const EdgeInsets.only(top: 16, bottom: 12),
    child: Text(text, style: Theme.of(context).textTheme.titleMedium),
  );

  Widget _field(
    TextEditingController controller,
    String label,
    String? Function(String?) validator, {
    TextInputType keyboard = TextInputType.number,
  }) => Padding(
    padding: const EdgeInsets.only(bottom: 12),
    child: TextFormField(
      controller: controller,
      keyboardType: keyboard,
      textCapitalization: keyboard == TextInputType.name ? TextCapitalization.words : TextCapitalization.none,
      decoration: InputDecoration(labelText: label),
      validator: validator,
    ),
  );
}
