import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../models/knowledge_models.dart';
import '../viewmodels/knowledge_viewmodel.dart';
import '../widgets/document_detail_sheet.dart';
import '../widgets/ingest_text_sheet.dart';

class KnowledgeView extends StatefulWidget {
  const KnowledgeView({super.key});

  @override
  State<KnowledgeView> createState() => _KnowledgeViewState();
}

class _KnowledgeViewState extends State<KnowledgeView> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<KnowledgeViewModel>().loadAll();
    });
  }

  Future<void> _openIngestTextSheet() async {
    final vm = context.read<KnowledgeViewModel>();
    final payload = await showModalBottomSheet<IngestTextPayload>(
      context: context,
      isScrollControlled: true,
      builder: (_) => IngestTextSheet(initialStrategy: vm.selectedStrategy),
    );
    if (payload == null || !mounted) return;
    await vm.ingestText(
      title: payload.title,
      category: payload.category,
      content: payload.content,
      chunkStrategy: payload.strategy,
    );
  }

  Future<void> _confirmDelete(KnowledgeDocument doc) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Xóa tài liệu nội quy?'),
        content: Text(
          'Tài liệu "${doc.title}" (v${doc.version}) sẽ bị xóa cùng toàn bộ vector và chỉ mục FTS5.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            style: FilledButton.styleFrom(
              backgroundColor: const Color(0xFFD92D20),
            ),
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    if (confirmed == true && mounted) {
      await context.read<KnowledgeViewModel>().deleteDocument(doc.id);
    }
  }

  Future<void> _openDetail(KnowledgeDocument doc) async {
    final detail =
        await context.read<KnowledgeViewModel>().loadDocumentDetail(doc.id);
    if (detail == null || !mounted) return;
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      builder: (_) => DocumentDetailSheet(detail: detail),
    );
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<KnowledgeViewModel>();

    return DefaultTabController(
      length: 2,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Kho nội quy RAG'),
          actions: [
            IconButton(
              tooltip: 'Làm mới',
              onPressed: vm.isLoading
                  ? null
                  : () => context.read<KnowledgeViewModel>().loadAll(),
              icon: const Icon(Icons.refresh),
            ),
          ],
          bottom: const TabBar(
            tabs: [
              Tab(text: 'Kho nội quy'),
              Tab(text: 'Câu chưa trả lời'),
            ],
          ),
        ),
        body: Column(
          children: [
            if (vm.errorMessage != null)
              _BannerBar(
                message: vm.errorMessage!,
                isError: true,
                onClose: () =>
                    context.read<KnowledgeViewModel>().clearMessages(),
              ),
            if (vm.statusMessage != null)
              _BannerBar(
                message: vm.statusMessage!,
                isError: false,
                onClose: () =>
                    context.read<KnowledgeViewModel>().clearMessages(),
              ),
            if (vm.isSubmitting) const LinearProgressIndicator(minHeight: 2),
            Expanded(
              child: vm.isLoading
                  ? const Center(child: CircularProgressIndicator())
                  : TabBarView(
                      children: [
                        _DocumentsTab(
                          vm: vm,
                          onUploadFile: () => context
                              .read<KnowledgeViewModel>()
                              .pickAndUploadFile(),
                          onIngestText: _openIngestTextSheet,
                          onOpenDetail: _openDetail,
                          onDelete: _confirmDelete,
                        ),
                        _UnansweredTab(items: vm.unansweredQuestions),
                      ],
                    ),
            ),
          ],
        ),
      ),
    );
  }
}

class _DocumentsTab extends StatelessWidget {
  const _DocumentsTab({
    required this.vm,
    required this.onUploadFile,
    required this.onIngestText,
    required this.onOpenDetail,
    required this.onDelete,
  });

  final KnowledgeViewModel vm;
  final VoidCallback onUploadFile;
  final VoidCallback onIngestText;
  final ValueChanged<KnowledgeDocument> onOpenDetail;
  final ValueChanged<KnowledgeDocument> onDelete;

  @override
  Widget build(BuildContext context) {
    final stats = vm.stats;
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        if (stats != null)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceAround,
                children: [
                  _StatCell(label: 'Hiệu lực', value: '${stats.activeDocuments}'),
                  _StatCell(label: 'Bản cũ', value: '${stats.archivedDocuments}'),
                  _StatCell(label: 'Chunk', value: '${stats.activeChunks}'),
                  _StatCell(label: 'Vector', value: '${stats.embeddedChunks}'),
                ],
              ),
            ),
          ),
        const SizedBox(height: 12),
        Row(
          children: [
            const Text(
              'Kiểu cắt đoạn: ',
              style: TextStyle(fontWeight: FontWeight.w600),
            ),
            const SizedBox(width: 8),
            ChoiceChip(
              label: const Text('Structure-Aware'),
              selected: vm.selectedStrategy == 'StructureAware',
              onSelected: (_) => vm.setChunkStrategy('StructureAware'),
            ),
            const SizedBox(width: 8),
            ChoiceChip(
              label: const Text('Agentic'),
              selected: vm.selectedStrategy == 'Agentic',
              onSelected: (_) => vm.setChunkStrategy('Agentic'),
            ),
          ],
        ),
        const SizedBox(height: 10),
        Row(
          children: [
            Expanded(
              child: FilledButton.icon(
                onPressed: vm.isSubmitting ? null : onUploadFile,
                icon: const Icon(Icons.upload_file_outlined),
                label: const Text('Tải file'),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: OutlinedButton.icon(
                onPressed: vm.isSubmitting ? null : onIngestText,
                icon: const Icon(Icons.edit_note_outlined),
                label: const Text('Dán văn bản'),
              ),
            ),
          ],
        ),
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          title: const Text('Hiện bản cũ (ARCHIVED)'),
          value: vm.includeArchived,
          onChanged: (v) => vm.toggleIncludeArchived(v),
        ),
        if (vm.documents.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 32),
            child: Center(
              child: Text(
                'Chưa có tài liệu nội quy nào. Hãy tải file (.docx, .pdf, .md, .txt) hoặc dán văn bản.',
                textAlign: TextAlign.center,
              ),
            ),
          )
        else
          ...vm.documents.map(
            (doc) => Card(
              margin: const EdgeInsets.only(bottom: 10),
              child: ListTile(
                onTap: () => onOpenDetail(doc),
                title: Text(
                  doc.title,
                  style: const TextStyle(fontWeight: FontWeight.w600),
                ),
                subtitle: Text(
                  'v${doc.version} · ${doc.status} · ${doc.chunkCount} đoạn · ${doc.chunkStrategy}',
                ),
                trailing: IconButton(
                  tooltip: 'Xóa tài liệu',
                  icon: const Icon(
                    Icons.delete_outline,
                    color: Color(0xFFD92D20),
                  ),
                  onPressed: vm.isSubmitting ? null : () => onDelete(doc),
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _UnansweredTab extends StatelessWidget {
  const _UnansweredTab({required this.items});

  final List<UnansweredQuestion> items;

  @override
  Widget build(BuildContext context) {
    if (items.isEmpty) {
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(24),
          child: Text(
            'Chưa có câu hỏi nào bot không trả lời được.',
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    return ListView.separated(
      padding: const EdgeInsets.all(16),
      itemCount: items.length,
      separatorBuilder: (_, _) => const SizedBox(height: 8),
      itemBuilder: (context, index) {
        final item = items[index];
        return Card(
          child: ListTile(
            leading: const Icon(Icons.help_outline, color: Color(0xFFD97706)),
            title: Text(item.question),
            subtitle: Text(item.reason),
          ),
        );
      },
    );
  }
}

class _StatCell extends StatelessWidget {
  const _StatCell({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        Text(
          value,
          style: Theme.of(context).textTheme.titleMedium?.copyWith(
                fontWeight: FontWeight.w800,
                color: Theme.of(context).colorScheme.primary,
              ),
        ),
        Text(label, style: Theme.of(context).textTheme.bodySmall),
      ],
    );
  }
}

class _BannerBar extends StatelessWidget {
  const _BannerBar({
    required this.message,
    required this.isError,
    required this.onClose,
  });

  final String message;
  final bool isError;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      color: isError ? const Color(0xFFFDECEC) : const Color(0xFFE3F5EE),
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
      child: Row(
        children: [
          Expanded(
            child: Text(
              message,
              style: TextStyle(
                color: isError
                    ? const Color(0xFFB42318)
                    : const Color(0xFF0A7C59),
                fontSize: 13,
              ),
            ),
          ),
          IconButton(
            onPressed: onClose,
            icon: const Icon(Icons.close, size: 18),
            visualDensity: VisualDensity.compact,
          ),
        ],
      ),
    );
  }
}
