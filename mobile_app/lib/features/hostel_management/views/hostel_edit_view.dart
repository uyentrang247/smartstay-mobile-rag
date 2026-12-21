import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../models/hostel_management_models.dart';
import '../viewmodels/hostel_management_viewmodel.dart';

class HostelEditView extends StatefulWidget {
  const HostelEditView({super.key});

  @override
  State<HostelEditView> createState() => _HostelEditViewState();
}

class _HostelEditViewState extends State<HostelEditView> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _nameCtrl;
  late final TextEditingController _addressCtrl;
  late final TextEditingController _phoneCtrl;
  late final TextEditingController _latCtrl;
  late final TextEditingController _lngCtrl;
  late final TextEditingController _elecCtrl;
  late final TextEditingController _waterCtrl;
  late final TextEditingController _serviceCtrl;
  bool _locating = false;

  @override
  void initState() {
    super.initState();
    final h = context.read<HostelManagementViewModel>().hostel;
    _nameCtrl = TextEditingController(text: h?.name ?? '');
    _addressCtrl = TextEditingController(text: h?.address ?? '');
    _phoneCtrl = TextEditingController(text: h?.phone ?? '');
    _latCtrl = TextEditingController(text: h?.latitude.toString() ?? '13.7590');
    _lngCtrl = TextEditingController(text: h?.longitude.toString() ?? '109.2190');
    _elecCtrl = TextEditingController(text: (h?.electricityPrice ?? 3500).round().toString());
    _waterCtrl = TextEditingController(text: (h?.waterPrice ?? 15000).round().toString());
    _serviceCtrl = TextEditingController(text: (h?.serviceFee ?? 100000).round().toString());
  }

  @override
  void dispose() {
    _nameCtrl.dispose();
    _addressCtrl.dispose();
    _phoneCtrl.dispose();
    _latCtrl.dispose();
    _lngCtrl.dispose();
    _elecCtrl.dispose();
    _waterCtrl.dispose();
    _serviceCtrl.dispose();
    super.dispose();
  }

  Future<void> _useCurrentGps() async {
    setState(() => _locating = true);
    final vm = context.read<HostelManagementViewModel>();
    final pos = await vm.fetchOneTapGps();
    if (!mounted) return;
    setState(() => _locating = false);

    if (pos != null) {
      _latCtrl.text = pos.lat.toStringAsFixed(6);
      _lngCtrl.text = pos.lng.toStringAsFixed(6);
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đã lấy tọa độ GPS hiện tại.')),
      );
    } else if (vm.errorMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(vm.errorMessage!)));
    }
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    final vm = context.read<HostelManagementViewModel>();
    final current = vm.hostel;
    if (current == null) return;

    final updated = MyHostelModel(
      id: current.id,
      name: _nameCtrl.text.trim(),
      address: _addressCtrl.text.trim(),
      phone: _phoneCtrl.text.trim(),
      latitude: double.parse(_latCtrl.text.trim()),
      longitude: double.parse(_lngCtrl.text.trim()),
      electricityPrice: double.tryParse(_elecCtrl.text.trim()) ?? 0,
      waterPrice: double.tryParse(_waterCtrl.text.trim()) ?? 0,
      serviceFee: double.tryParse(_serviceCtrl.text.trim()) ?? 0,
    );

    final ok = await vm.saveHostel(updated);
    if (!mounted) return;
    if (ok) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đã cập nhật thông tin khu trọ.')),
      );
      Navigator.pop(context);
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(vm.errorMessage ?? 'Cập nhật thất bại.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<HostelManagementViewModel>();

    return Scaffold(
      appBar: AppBar(title: const Text('Sửa thông tin khu trọ')),
      body: Form(
        key: _formKey,
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            TextFormField(
              controller: _nameCtrl,
              decoration: const InputDecoration(labelText: 'Tên khu trọ'),
              validator: (v) => (v == null || v.trim().isEmpty) ? 'Nhập tên khu trọ' : null,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _addressCtrl,
              decoration: const InputDecoration(labelText: 'Địa chỉ'),
              validator: (v) => (v == null || v.trim().isEmpty) ? 'Nhập địa chỉ' : null,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _phoneCtrl,
              decoration: const InputDecoration(labelText: 'Số điện thoại liên hệ'),
              keyboardType: TextInputType.phone,
            ),
            const SizedBox(height: 16),

            // Nút GPS 1 chạm
            FilledButton.tonalIcon(
              onPressed: _locating ? null : _useCurrentGps,
              icon: _locating
                  ? const SizedBox(
                      width: 18,
                      height: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Icon(Icons.my_location),
              label: const Text('Dùng vị trí hiện tại'),
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: TextFormField(
                    controller: _latCtrl,
                    decoration: const InputDecoration(labelText: 'Vĩ độ (Latitude)'),
                    keyboardType: const TextInputType.numberWithOptions(decimal: true, signed: true),
                    validator: (v) => double.tryParse(v ?? '') == null ? 'Sai tọa độ' : null,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: TextFormField(
                    controller: _lngCtrl,
                    decoration: const InputDecoration(labelText: 'Kinh độ (Longitude)'),
                    keyboardType: const TextInputType.numberWithOptions(decimal: true, signed: true),
                    validator: (v) => double.tryParse(v ?? '') == null ? 'Sai tọa độ' : null,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _elecCtrl,
              decoration: const InputDecoration(labelText: 'Giá điện (đ/kWh)'),
              keyboardType: TextInputType.number,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _waterCtrl,
              decoration: const InputDecoration(labelText: 'Giá nước (đ/m³)'),
              keyboardType: TextInputType.number,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _serviceCtrl,
              decoration: const InputDecoration(labelText: 'Phí dịch vụ (đ/tháng)'),
              keyboardType: TextInputType.number,
            ),
            const SizedBox(height: 24),
            FilledButton(
              onPressed: vm.isSaving ? null : _submit,
              child: vm.isSaving
                  ? const SizedBox(
                      width: 20,
                      height: 20,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Text('Lưu thay đổi'),
            ),
          ],
        ),
      ),
    );
  }
}
