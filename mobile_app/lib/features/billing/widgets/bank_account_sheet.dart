import 'package:flutter/material.dart';
import '../viewmodels/invoice_list_viewmodel.dart';

Future<bool?> showBankAccountSheet(
  BuildContext context,
  InvoiceListViewModel vm,
) {
  return showModalBottomSheet<bool>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (_) => _BankAccountSheet(vm: vm),
  );
}

class _BankAccountSheet extends StatefulWidget {
  const _BankAccountSheet({required this.vm});
  final InvoiceListViewModel vm;

  @override
  State<_BankAccountSheet> createState() => _BankAccountSheetState();
}

class _BankAccountSheetState extends State<_BankAccountSheet> {
  final _formKey = GlobalKey<FormState>();
  late String _bankCode;
  late final TextEditingController _accountNumberCtrl;
  late final TextEditingController _accountNameCtrl;

  @override
  void initState() {
    super.initState();
    final current = widget.vm.bankAccount;
    final banks = widget.vm.supportedBanks;
    _bankCode = current?.bankCode.isNotEmpty == true
        ? current!.bankCode
        : (banks.isNotEmpty ? banks.first.code : 'MB');
    _accountNumberCtrl =
        TextEditingController(text: current?.accountNumber ?? '');
    _accountNameCtrl = TextEditingController(text: current?.accountName ?? '');
  }

  @override
  void dispose() {
    _accountNumberCtrl.dispose();
    _accountNameCtrl.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    final ok = await widget.vm.saveBankAccount(
      bankCode: _bankCode,
      accountNumber: _accountNumberCtrl.text,
      accountName: _accountNameCtrl.text,
    );
    if (!mounted) return;
    if (ok) {
      Navigator.pop(context, true);
    } else if (widget.vm.actionError != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(widget.vm.actionError!)),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final banks = widget.vm.supportedBanks;
    return ListenableBuilder(
      listenable: widget.vm,
      builder: (context, _) => SingleChildScrollView(
        padding: EdgeInsets.fromLTRB(
          20,
          20,
          20,
          20 + MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                'Tài khoản ngân hàng nhận VietQR',
                style: Theme.of(context)
                    .textTheme
                    .titleMedium
                    ?.copyWith(fontWeight: FontWeight.bold),
              ),
              const SizedBox(height: 14),
              DropdownButtonFormField<String>(
                initialValue: banks.any((b) => b.code == _bankCode)
                    ? _bankCode
                    : null,
                decoration: const InputDecoration(labelText: 'Ngân hàng'),
                items: banks
                    .map(
                      (b) => DropdownMenuItem(
                        value: b.code,
                        child: Text('${b.name} (${b.code})'),
                      ),
                    )
                    .toList(),
                onChanged: (v) {
                  if (v != null) setState(() => _bankCode = v);
                },
                validator: (v) =>
                    v == null || v.isEmpty ? 'Vui lòng chọn ngân hàng.' : null,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _accountNumberCtrl,
                decoration: const InputDecoration(labelText: 'Số tài khoản'),
                validator: (v) {
                  final text = (v ?? '').trim();
                  if (text.length < 6 || text.length > 25) {
                    return 'Số tài khoản từ 6 đến 25 ký tự.';
                  }
                  if (!RegExp(r'^[a-zA-Z0-9]+$').hasMatch(text)) {
                    return 'Chỉ nhập chữ và số, không khoảng trắng.';
                  }
                  return null;
                },
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _accountNameCtrl,
                textCapitalization: TextCapitalization.characters,
                decoration: const InputDecoration(
                  labelText: 'Tên chủ tài khoản',
                  hintText: 'VD: NGUYEN VAN AN',
                ),
                validator: (v) => (v ?? '').trim().length < 2
                    ? 'Vui lòng nhập tên chủ tài khoản.'
                    : null,
              ),
              const SizedBox(height: 16),
              FilledButton(
                onPressed: widget.vm.isSubmitting ? null : _submit,
                child: Text(
                  widget.vm.isSubmitting ? 'Đang lưu...' : 'Lưu tài khoản',
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}