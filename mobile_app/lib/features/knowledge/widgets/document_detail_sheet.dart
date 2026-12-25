import 'package:flutter/material.dart';

import '../models/knowledge_models.dart';

class DocumentDetailSheet extends StatelessWidget {
  const DocumentDetailSheet({
    super.key,
    required this.detail,
  });

  final KnowledgeDocumentDetail detail;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return DraggableScrollableSheet(
      expand: false,
      initialChildSize: 0.72,
      minChildSize: 0.45,
      maxChildSize: 0.92,
      builder: (context, scrollController) => Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 8, 8),
            child: Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        detail.title,
                        style: theme.textTheme.titleMedium?.copyWith(
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        'v${detail.version} · ${detail.status} · ${detail.chunkStrategy} · ${detail.chunks.length} đoạn',
                        style: theme.textTheme.bodySmall?.copyWith(
                          color: const Color(0xFF526662),
                        ),
                      ),
                    ],
                  ),
                ),
                IconButton(
                  onPressed: () => Navigator.of(context).pop(),
                  icon: const Icon(Icons.close),
                ),
              ],
            ),
          ),
          const Divider(height: 1),
          Expanded(
            child: detail.chunks.isEmpty
                ? const Center(
                    child: Text('Tài liệu chưa có đoạn chunk nào.'),
                  )
                : ListView.separated(
                    controller: scrollController,
                    padding: const EdgeInsets.all(16),
                    itemCount: detail.chunks.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 10),
                    itemBuilder: (context, index) {
                      final chunk = detail.chunks[index];
                      return Card(
                        child: Padding(
                          padding: const EdgeInsets.all(12),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 8,
                                      vertical: 2,
                                    ),
                                    decoration: BoxDecoration(
                                      color: const Color(0xFFE3F5EE),
                                      borderRadius: BorderRadius.circular(999),
                                    ),
                                    child: Text(
                                      'Chunk #${chunk.chunkIndex + 1}',
                                      style: const TextStyle(
                                        fontSize: 11,
                                        fontWeight: FontWeight.w700,
                                        color: Color(0xFF0A7C59),
                                      ),
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  Expanded(
                                    child: Text(
                                      chunk.headingPath.isEmpty
                                          ? 'Nội dung chung'
                                          : chunk.headingPath,
                                      style: theme.textTheme.labelMedium
                                          ?.copyWith(
                                        fontWeight: FontWeight.w700,
                                      ),
                                      overflow: TextOverflow.ellipsis,
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 6),
                              Text(
                                chunk.content,
                                style: theme.textTheme.bodySmall,
                              ),
                              const SizedBox(height: 6),
                              Text(
                                '~${chunk.tokenEstimate} tokens · '
                                '${chunk.embeddingModel.isEmpty ? 'FTS5' : '${chunk.embeddingModel} (${chunk.embeddingDimension}d)'}',
                                style: theme.textTheme.labelSmall?.copyWith(
                                  color: const Color(0xFF5D6B68),
                                ),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
          ),
        ],
      ),
    );
  }
}
