import 'package:flutter/material.dart';

class IngestTextPayload {
  const IngestTextPayload({
    required this.title,
    required this.category,
    required this.content,
    required this.strategy,
  });

  final String title;
  final String category;
  final String content;
  final String strategy;
}

class IngestTextSheet extends StatefulWidget {
  const IngestTextSheet({
    super.key,
    required this.initialStrategy,
  });

  final String initialStrategy;

  @override
  State<IngestTextSheet> createState() => _IngestTextSheetState();
}

class _IngestTextSheetState extends State<IngestTextSheet> {
  final _formKey = GlobalKey<FormState>();
  final _titleController = TextEditingController();
  final _contentController = TextEditingController();
  String _category = 'NOI_QUY';
  late String _strategy = widget.initialStrategy;

  @override
  void dispose() {
    _titleController.dispose();
    _contentController.dispose();
    super.dispose();
  }

  void _submit() {
    if (!_formKey.currentState!.validate()) return;
    Navigator.of(context).pop(
      IngestTextPayload(
        title: _titleController.text.trim(),
        category: _category,
        content: _contentController.text.trim(),
        strategy: _strategy,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;
    return Padding(
      padding: EdgeInsets.fromLTRB(16, 16, 16, bottomInset + 16),
      child: SingleChildScrollView(
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                'Nhập / dán nội quy mới',
                style: Theme.of(context)
                    .textTheme
                    .titleMedium
                    ?.copyWith(fontWeight: FontWeight.w700),
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _titleController,
                decoration: const InputDecoration(
                  labelText: 'Tiêu đề tài liệu',
                  hintText: 'VD: Nội quy nhà trọ 2026',
                ),
                validator: (v) =>
                    (v == null || v.trim().isEmpty) ? 'Nhập tiêu đề' : null,
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: DropdownButtonFormField<String>(
                      initialValue: _category,
                      decoration: const InputDecoration(labelText: 'Danh mục'),
                      items: const [
                        DropdownMenuItem(
                            value: 'NOI_QUY', child: Text('Nội quy')),
                        DropdownMenuItem(
                            value: 'DIEN_NUOC', child: Text('Điện nước')),
                        DropdownMenuItem(
                            value: 'HOP_DONG', child: Text('Hợp đồng')),
                      ],
                      onChanged: (v) {
                        if (v != null) setState(() => _category = v);
                      },
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: DropdownButtonFormField<String>(
                      initialValue: _strategy,
                      decoration: const InputDecoration(labelText: 'Chunking'),
                      items: const [
                        DropdownMenuItem(
                            value: 'StructureAware',
                            child: Text('Structure-Aware')),
                        DropdownMenuItem(
                            value: 'Agentic', child: Text('Agentic')),
                      ],
                      onChanged: (v) {
                        if (v != null) setState(() => _strategy = v);
                      },
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 10),
              TextFormField(
                controller: _contentController,
                minLines: 5,
                maxLines: 8,
                decoration: const InputDecoration(
                  labelText: 'Nội dung nội quy',
                  hintText: '# Điều 1: Giờ đóng cổng\nCổng đóng lúc 23h00...',
                  alignLabelWithHint: true,
                ),
                validator: (v) =>
                    (v == null || v.trim().isEmpty) ? 'Nhập nội dung' : null,
              ),
              const SizedBox(height: 14),
              FilledButton.icon(
                onPressed: _submit,
                icon: const Icon(Icons.save_outlined),
                label: const Text('Lưu & lập chỉ mục'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
